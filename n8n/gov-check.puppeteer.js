// Fayed — Government commercial-registry check (استعلام عن سجل تجاري) for an n8n Code node.
//
// Ported from the proven PlaywrightGovernmentVerifier flow. Runs inside an n8n "Code" node
// (JavaScript). Requires a self-hosted n8n where the Code node can require Puppeteer:
//   - install puppeteer in the n8n instance
//   - set env NODE_FUNCTION_ALLOW_EXTERNAL=puppeteer
//   - the n8n host MUST have an Egyptian IP (digital.gov.eg geo-blocks foreign IPs)
//
// Input  (from the Webhook node):  { "commercialRegistryNo": "...", "taxNo": "..." }
// Output (to Respond to Webhook):  { "status": "...", "message": "...", "entries": [ ... ] }
//
// Credentials come from n8n env vars GOV_MOBILE / GOV_PASSWORD (never hard-code them).

const puppeteer = require('puppeteer');

const SERVICE_URL =
  'https://digital.gov.eg/categories/terms/%D8%A7%D8%B3%D8%AA%D8%B9%D9%84%D8%A7%D9%85-%D8%B9%D9%86-%D8%B3%D8%AC%D9%84-%D8%AA%D8%AC%D8%A7%D8%B1%D9%8A';

const body = ($input.first().json.body) || $input.first().json || {};
const taxNo = String(body.taxNo || '').replace(/\D/g, '');
const regNo = String(body.commercialRegistryNo || '').replace(/\D/g, '');
const MOBILE = $env.GOV_MOBILE;
const PASSWORD = $env.GOV_PASSWORD;
const T = 45000;

function fail(message) { return [{ json: { status: 'Failed', message, entries: [] } }]; }

if (!taxNo && !regNo) return fail('No registry or tax number to check.');
if (!MOBILE || !PASSWORD) return fail('GOV_MOBILE / GOV_PASSWORD env vars are not set.');

const browser = await puppeteer.launch({
  headless: 'new',
  args: ['--no-sandbox', '--disable-setuid-sandbox', '--lang=ar-EG'],
});

try {
  const page = await browser.newPage();
  page.setDefaultTimeout(T);
  await page.goto(SERVICE_URL, { waitUntil: 'domcontentloaded' });

  // Dispatch a click straight to the element carrying `text` (bubbles to React) — beats overlays.
  const clickByText = (p, text) => p.evaluate((t) => {
    const el = [...document.querySelectorAll('button,a,label,span,div,input,li')]
      .find(e => ((e.innerText || e.textContent || e.value || '').trim()).includes(t));
    if (el) { (el.closest('button,a,label,[role=button]') || el)
      .dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true })); return true; }
    return false;
  }, text);

  const isAuthed = (p) => p.evaluate(() => {
    const nodes = [...document.querySelectorAll('button,a,span,div')];
    return !nodes.some(e => (e.innerText || e.textContent || '').trim().includes('تسجيل الدخول')
      && e.offsetParent !== null);
  });

  // ── Login (only if the portal shows a "تسجيل الدخول" entry) ─────────────────────────────
  if (!(await isAuthed(page))) {
    const popupPromise = new Promise((resolve) => {
      browser.once('targetcreated', async (t) => { try { resolve(await t.page()); } catch { resolve(null); } });
    });
    await clickByText(page, 'تسجيل الدخول');
    const popup = await Promise.race([popupPromise, new Promise(r => setTimeout(() => r(null), 12000))]);
    const login = popup || page;
    await login.waitForSelector('#username, input[name=username], input[type=tel]', { visible: true });

    // Two-step Keycloak: mobile -> #kc-login, then password -> #kc-login.
    await login.type('#username, input[name=username], input[type=tel]', MOBILE).catch(async () => {
      const h = await login.$('#username, input[name=username], input[type=tel]'); await h.type(MOBILE);
    });
    await login.click('#kc-login, input[type=submit], button[type=submit]');
    await login.waitForSelector('#password, input[name=password], input[type=password]', { visible: true });
    await login.type('#password, input[name=password], input[type=password]', PASSWORD);
    await login.click('#kc-login, input[type=submit], button[type=submit]');

    // Wait for the MAIN tab to pick up the session (popup postMessages the opener) — no reload.
    let ok = false;
    for (let i = 0; i < 90 && !ok; i++) { ok = await isAuthed(page).catch(() => false); if (!ok) await new Promise(r => setTimeout(r, 500)); }
    if (!ok) return fail('Signed in on the login form but the portal tab did not pick up the session (OTP or handshake).');
  }

  // ── Wizard ─────────────────────────────────────────────────────────────────────────────
  await clickByText(page, 'أوافق');                 // accept terms
  await clickByText(page, 'بدء الخدمة');            // start
  await new Promise(r => setTimeout(r, 2500));

  if (taxNo) { await clickByText(page, 'البحث بالرقم الضريبي'); }
  else { await clickByText(page, 'البحث برقم السجل التجاري'); }
  await new Promise(r => setTimeout(r, 800));

  await page.evaluate((num) => {
    const inp = document.querySelector('input[type=text], input:not([type])');
    if (inp) { inp.focus(); inp.value = num;
      inp.dispatchEvent(new Event('input', { bubbles: true }));
      inp.dispatchEvent(new Event('change', { bubbles: true })); }
  }, taxNo || regNo);
  await clickByText(page, 'التالي');

  // ── Result: entries, or "لقد حدث خطأ" toast (= NotFound) ────────────────────────────────
  const outcome = await Promise.race([
    page.waitForFunction(() => document.body.innerText.includes('الرقم الموحد للسجل التجارى'), { timeout: T })
      .then(() => 'results').catch(() => 'timeout'),
    page.waitForFunction(() => document.body.innerText.includes('لقد حدث خطأ'), { timeout: T })
      .then(() => 'notfound').catch(() => 'timeout'),
  ]);

  if (outcome === 'notfound')
    return [{ json: { status: 'NotFound', message: 'No commercial registry exists for this number (لقد حدث خطأ).', entries: [] } }];
  if (outcome !== 'results')
    return fail('Timed out waiting for the portal results.');

  const entries = await page.evaluate(() => {
    const out = [];
    for (const chip of [...document.querySelectorAll('*')].filter(e => /^\d{10,}$/.test((e.innerText || '').trim()))) {
      const card = chip.closest('div');
      const text = card ? card.innerText : '';
      const lines = text.split('\n').map(s => s.trim()).filter(Boolean);
      out.push({
        unifiedCode: (chip.innerText || '').trim(),
        title: lines.find(l => l.includes('برقم') || l.includes('سجل')) || null,
        governorate: lines.find(l => l.startsWith('محافظة')) || null,
        openedOn: lines.find(l => l.includes('تاريخ الافتتاح')) || null,
      });
    }
    return out;
  });

  return [{ json: {
    status: entries.length ? 'Confirmed' : 'NotFound',
    message: entries.length ? `Government portal returned ${entries.length} registry entr${entries.length === 1 ? 'y' : 'ies'}.` : 'No registry found.',
    entries,
  } }];
} catch (e) {
  return fail('Government check failed: ' + e.message);
} finally {
  await browser.close();
}
