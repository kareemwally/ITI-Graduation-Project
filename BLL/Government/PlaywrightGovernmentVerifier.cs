using System.Text.RegularExpressions;
using DAL.Models.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Playwright;

namespace BLL.Government
{
    /// <summary>
    /// Drives the real استعلام عن سجل تجاري wizard on digital.gov.eg with a headless browser.
    ///
    /// Auth model (two layers, self-healing):
    ///  1. Session cache — a Playwright storage-state file holds the trusted-device cookies that
    ///     make the portal skip OTP. Reused on every check; the fast path.
    ///  2. Credential refresh — when the cached session is missing/expired, the verifier logs in
    ///     with the stored government credentials (Gov:Username / Gov:Password, kept in
    ///     user-secrets, never in appsettings) and re-saves the session. If the portal challenges
    ///     that fresh login with OTP (which it may, since the automation context has no
    ///     trusted-device cookie), the check fails cleanly and asks an admin to run a one-time
    ///     headed <see cref="CaptureSessionAsync"/>.
    /// The wizard is driven only through step 2 (results); the payment step is never reached.
    /// Text/label locators are used so minor UI changes don't break the flow; login selectors are
    /// configurable because the SSO page markup must be confirmed against the live site.
    /// </summary>
    public class PlaywrightGovernmentVerifier : IGovernmentRegistryVerifier
    {
        private readonly string _serviceUrl;
        private readonly string _loginUrl;
        private readonly string _storageStatePath;
        private readonly bool _headless;
        private readonly float _timeoutMs;
        private readonly bool _debug;
        private readonly string _debugPath;
        private readonly bool _reuseSession;
        private readonly string? _mobile;
        private readonly string? _password;
        private readonly string _mobileSelector;
        private readonly string _passwordSelector;
        private readonly string _submitSelector;
        private readonly string _otpSelector;

        public PlaywrightGovernmentVerifier(IConfiguration configuration)
        {
            _serviceUrl = configuration["Gov:ServiceUrl"]
                ?? "https://digital.gov.eg/categories/terms/%D8%A7%D8%B3%D8%AA%D8%B9%D9%84%D8%A7%D9%85-%D8%B9%D9%86-%D8%B3%D8%AC%D9%84-%D8%AA%D8%AC%D8%A7%D8%B1%D9%8A";
            _loginUrl = configuration["Gov:LoginUrl"] ?? "https://digital.gov.eg/login";
            _storageStatePath = configuration["Gov:StorageStatePath"]
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                "Fayed", "gov-session.json");
            _headless = !bool.TryParse(configuration["Gov:Headed"], out var headed) || !headed;
            _timeoutMs = float.TryParse(configuration["Gov:TimeoutSeconds"], out var s) ? s * 1000 : 60_000;
            _debug = bool.TryParse(configuration["Gov:Debug"], out var dbg) && dbg;
            _debugPath = configuration["Gov:DebugPath"] ?? Path.GetTempPath();
            // Reusing a cached session is faster but the portal's SSO cookies make a re-login flaky;
            // default to a clean fresh login per check (reliable). Opt in with Gov:ReuseSession=true.
            _reuseSession = bool.TryParse(configuration["Gov:ReuseSession"], out var rs) && rs;

            // Digital Egypt (Keycloak) login is two-step: mobile number -> "التالي", then
            // password -> "تسجيل الدخول". Selectors/button texts are overridable via config.
            _mobile = configuration["Gov:Mobile"] ?? configuration["Gov:Username"];
            _password = configuration["Gov:Password"];
            _mobileSelector = configuration["Gov:MobileSelector"]
                ?? "input#username, input[name='username'], input[type='tel']";
            _passwordSelector = configuration["Gov:PasswordSelector"]
                ?? "input#password, input[name='password'], input[type='password']";
            // Keycloak's login/next control keeps a stable id across both steps; the visible label
            // ("التالى" then "تسجيل الدخول") is an input value, so we click by control, not text.
            _submitSelector = configuration["Gov:SubmitSelector"]
                ?? "#kc-login, input[type='submit'], button[type='submit']";
            _otpSelector = configuration["Gov:OtpSelector"]
                ?? "input[name='otp'], input[autocomplete='one-time-code'], input[name='code']";
        }

        public string Name => "Playwright";

        private bool HasCredentials => !string.IsNullOrWhiteSpace(_mobile) && !string.IsNullOrWhiteSpace(_password);

        public async Task<GovRegistryCheckResult> VerifyAsync(
            string? commercialRegistryNo, string? taxNo, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(commercialRegistryNo) && string.IsNullOrWhiteSpace(taxNo))
                return GovRegistryCheckResult.Failed("No registry or tax number to check.");

            var useCachedSession = _reuseSession && File.Exists(_storageStatePath);
            if (!useCachedSession && !HasCredentials)
                return GovRegistryCheckResult.Failed(
                    "No usable government session and no credentials configured. Set Gov:Mobile / Gov:Password " +
                    "(user-secrets), or capture a session via POST /api/verification/government/session/refresh.");

            try
            {
                using var playwright = await Playwright.CreateAsync();
                await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = _headless });

                // Reuse the cached session only when opted in; otherwise a clean context we log into.
                var contextOptions = new BrowserNewContextOptions { Locale = "ar-EG" };
                if (useCachedSession)
                    contextOptions.StorageStatePath = _storageStatePath;

                await using var context = await browser.NewContextAsync(contextOptions);
                var page = await context.NewPageAsync();
                page.SetDefaultTimeout(_timeoutMs);

                await page.GotoAsync(_serviceUrl, new() { WaitUntil = WaitUntilState.NetworkIdle });

                if (_debug) await DumpAsync(page, "1-landing");

                // The service page is public, but the wizard needs a signed-in citizen. When the
                // cached session isn't active, the terms page shows a "تسجيل الدخول" entry that
                // redirects to the Keycloak login — click it, then log in with the credentials.
                if (!await IsAuthenticatedAsync(page))
                {
                    if (!HasCredentials && !File.Exists(_storageStatePath))
                        return GovRegistryCheckResult.Failed(
                            "Not signed in to the government portal and no credentials configured. " +
                            "Set Gov:Mobile / Gov:Password, or capture a session via session/refresh.");

                    // The portal opens the Keycloak login in a popup and, once it succeeds, the
                    // popup's callback postMessages the token back to THIS (still-alive) tab. So we
                    // drive the login inside the popup and then wait for the main tab to pick up the
                    // session — without reloading it (a reload would destroy the PKCE/opener state).
                    var popupWait = context.WaitForPageAsync();
                    await ClickLoginEntryAsync(page);

                    IPage? popup = null;
                    try { popup = await popupWait.WaitAsync(TimeSpan.FromSeconds(12), cancellationToken); }
                    catch (TimeoutException) { /* no popup — same-tab login */ }

                    if (popup is not null)
                    {
                        await popup.WaitForLoadStateAsync(LoadState.DOMContentLoaded);
                        popup.SetDefaultTimeout(_timeoutMs);
                    }

                    var authError = await RefreshWithCredentialsAsync(context, popup ?? page, cancellationToken);
                    if (authError is not null)
                        return GovRegistryCheckResult.Failed(authError);

                    // Poll the main tab for the session (postMessage handshake) — no reload.
                    var authed = false;
                    for (var i = 0; i < 90 && !authed; i++)
                    {
                        authed = await IsAuthenticatedAsync(page);
                        if (!authed) await Task.Delay(500, cancellationToken);
                    }
                    if (_debug) await DumpAsync(page, "3-after-login");

                    if (!authed)
                        return GovRegistryCheckResult.Failed(
                            "Signed in on the login page but the portal tab did not pick up the session " +
                            "(likely an OTP step or the popup handshake). Try a one-time headed session/refresh.");

                    // Optionally persist the authenticated session, then land on the service page.
                    if (_reuseSession)
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(_storageStatePath)!);
                        await context.StorageStateAsync(new() { Path = _storageStatePath });
                    }
                    await page.GotoAsync(_serviceUrl, new() { WaitUntil = WaitUntilState.DOMContentLoaded });
                }

                if (_debug) await DumpAsync(page, "4-terms");

                // Terms page: tick "أوافق على الشروط والأحكام" and press "بدء الخدمة".
                // Dispatch the click straight to the element (bubbles to React's handler) — a sticky
                // header / chat widget on the portal otherwise intercepts a positional click.
                await AcceptTermsAsync(page);
                var start = page.GetByText("بدء الخدمة", new() { Exact = false }).First;
                if (await start.IsVisibleAsync())
                {
                    await start.DispatchEventAsync("click");
                    await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
                }
                if (_debug) await DumpAsync(page, "5-step1");

                // Step 1: prefer the tax-number search (the unified-code search is unreliable on
                // the portal), fall back to the registry-number search.
                string number;
                if (!string.IsNullOrWhiteSpace(taxNo))
                {
                    await page.GetByText("البحث بالرقم الضريبي").First.DispatchEventAsync("click");
                    number = DigitsOnly(taxNo);
                }
                else
                {
                    await page.GetByText("البحث برقم السجل التجاري").First.DispatchEventAsync("click");
                    number = DigitsOnly(commercialRegistryNo!);
                }

                var input = page.Locator("input[type=text], input:not([type])").First;
                await input.FillAsync(number);
                await page.GetByText("التالي", new() { Exact = false }).First.DispatchEventAsync("click");

                // Step 2: either result cards (each carrying a unified-code chip), or the
                // "لقد حدث خطأ" toast which — per the portal's behaviour — means no registry
                // exists for that number (i.e. NotFound, not a technical failure).
                var resultChip = page.GetByText("الرقم الموحد للسجل التجارى").First;
                var notFoundToast = page.GetByText("لقد حدث خطأ").First;

                var winner = await Task.WhenAny(
                    WaitFor(resultChip, "results"),
                    WaitFor(notFoundToast, "notfound"),
                    Task.Delay(TimeSpan.FromMilliseconds(_timeoutMs), cancellationToken)
                        .ContinueWith(_ => "timeout", cancellationToken));

                switch (await winner)
                {
                    case "results":
                        var entries = await ScrapeEntriesAsync(page);
                        return new GovRegistryCheckResult
                        {
                            Status = entries.Count > 0 ? GovCheckStatus.Confirmed : GovCheckStatus.NotFound,
                            Entries = entries,
                            Message = entries.Count > 0
                                ? $"Government portal returned {entries.Count} registry entr{(entries.Count == 1 ? "y" : "ies")}."
                                : "No registry found for this number on the government portal."
                        };

                    case "notfound":
                        return new GovRegistryCheckResult
                        {
                            Status = GovCheckStatus.NotFound,
                            Message = "No commercial registry exists for this number on the government portal (لقد حدث خطأ)."
                        };

                    default:
                        return GovRegistryCheckResult.Failed(
                            "Timed out waiting for the portal's results step.");
                }
            }
            catch (PlaywrightException ex) when (ex.Message.Contains("Executable doesn't exist"))
            {
                return GovRegistryCheckResult.Failed(
                    "Playwright browser is not installed on this machine. Run: " +
                    "pwsh Fayed-API/bin/Debug/net9.0/playwright.ps1 install chromium");
            }
            catch (Exception ex)
            {
                return GovRegistryCheckResult.Failed($"Government check failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Opens a headed browser on the portal and waits for a human to complete the login
        /// (including OTP), then persists the session cookies for the headless verifier.
        /// Only meaningful on a machine with a display — i.e. the admin's own machine.
        /// </summary>
        public async Task<GovRegistryCheckResult> CaptureSessionAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                using var playwright = await Playwright.CreateAsync();
                await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = false });
                await using var context = await browser.NewContextAsync(new() { Locale = "ar-EG" });
                var page = await context.NewPageAsync();

                await page.GotoAsync(_serviceUrl);

                // Give the human up to 5 minutes to finish logging in. We poll for the logged-in
                // greeting ("أهلا") that the portal header shows once authenticated.
                var deadline = DateTime.UtcNow.AddMinutes(5);
                while (DateTime.UtcNow < deadline)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (!IsLoginPage(page.Url) &&
                        await page.GetByText("أهلا", new() { Exact = false }).First.IsVisibleAsync())
                        break;
                    await Task.Delay(2000, cancellationToken);
                }

                Directory.CreateDirectory(Path.GetDirectoryName(_storageStatePath)!);
                await context.StorageStateAsync(new() { Path = _storageStatePath });

                return new GovRegistryCheckResult
                {
                    Status = GovCheckStatus.Confirmed,
                    Message = $"Government session captured to {_storageStatePath}."
                };
            }
            catch (PlaywrightException ex) when (ex.Message.Contains("Executable doesn't exist"))
            {
                return GovRegistryCheckResult.Failed(
                    "Playwright browser is not installed on this machine. Run: " +
                    "pwsh Fayed-API/bin/Debug/net9.0/playwright.ps1 install chromium");
            }
            catch (Exception ex)
            {
                return GovRegistryCheckResult.Failed($"Session capture failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Logs in with the stored government credentials and persists the refreshed session.
        /// Returns null on success, or a human-readable reason it could not authenticate
        /// (including OTP being requested — which the headless flow cannot satisfy).
        /// </summary>
        private async Task<string?> RefreshWithCredentialsAsync(
            IBrowserContext context, IPage page, CancellationToken cancellationToken)
        {
            if (!HasCredentials)
                return "Government session expired and no credentials are configured " +
                       "(Gov:Mobile / Gov:Password). Capture a session via session/refresh.";

            // Make sure we're on the login page.
            if (!IsLoginPage(page.Url) && !await HasMobileFieldAsync(page))
                await page.GotoAsync(_loginUrl, new() { WaitUntil = WaitUntilState.DOMContentLoaded });

            if (_debug) await DumpAsync(page, "login-mobile");

            try
            {
                // Step 1: mobile number -> submit ("التالى").
                await page.Locator(_mobileSelector).First.WaitForAsync(new() { State = WaitForSelectorState.Visible });
                await page.Locator(_mobileSelector).First.FillAsync(_mobile!);
                await page.Locator(_submitSelector).First.ClickAsync();
                try { await page.WaitForLoadStateAsync(LoadState.NetworkIdle); } catch { /* nav */ }

                if (_debug && !page.IsClosed) await DumpAsync(page, "login-after-mobile");

                // Step 2: password -> submit ("تسجيل الدخول"). Skip if the popup already closed
                // (some SSO flows complete right after the mobile step).
                if (!page.IsClosed)
                {
                    await page.Locator(_passwordSelector).First.WaitForAsync(
                        new() { State = WaitForSelectorState.Visible, Timeout = 20_000 });
                    await page.Locator(_passwordSelector).First.FillAsync(_password!);
                    await page.Locator(_submitSelector).First.ClickAsync();
                    try { await page.WaitForLoadStateAsync(LoadState.NetworkIdle); } catch { /* nav/close */ }
                }
            }
            catch (Exception ex)
            {
                // A closed popup almost always means the OIDC login finished and the window
                // auto-closed — treat that as success and let the caller confirm via the main page.
                if (!page.IsClosed && !await SafeIsOtpAsync(page))
                    return "Could not drive the government login form (selectors may need updating — " +
                           $"Gov:MobileSelector / Gov:PasswordSelector / Gov:SubmitSelector): {ex.Message}";
            }

            if (_debug && !page.IsClosed) await DumpAsync(page, "login-after-submit");

            // A fresh (untrusted-device) login may still be challenged with OTP.
            if (await SafeIsOtpAsync(page))
                return "The government portal requested an OTP for this login. A headless login " +
                       "cannot complete it — run POST /api/verification/government/session/refresh once " +
                       "(headed, enter the OTP) to seed a trusted session; credential refresh then works after.";

            if (!page.IsClosed && (IsLoginPage(page.Url) || await HasPasswordFieldAsync(page)))
                return "Government login failed — check Gov:Mobile / Gov:Password (or the login page changed).";

            // The caller confirms the main tab picked up the session and persists it if configured.
            return null;
        }

        private async Task<bool> HasPasswordFieldAsync(IPage page)
        {
            try { return await page.Locator(_passwordSelector).First.IsVisibleAsync(); }
            catch { return false; }
        }

        private async Task<bool> HasMobileFieldAsync(IPage page)
        {
            try { return await page.Locator(_mobileSelector).First.IsVisibleAsync(); }
            catch { return false; }
        }

        /// <summary>Signed in when the portal shows no visible "تسجيل الدخول" entry.</summary>
        private static async Task<bool> IsAuthenticatedAsync(IPage page)
        {
            try
            {
                var login = page.GetByText("تسجيل الدخول", new() { Exact = false });
                var count = await login.CountAsync();
                for (var i = 0; i < count; i++)
                    if (await login.Nth(i).IsVisibleAsync())
                        return false;
                return true;
            }
            catch { return false; }
        }

        private static async Task ClickLoginEntryAsync(IPage page)
        {
            await page.GetByText("تسجيل الدخول", new() { Exact = false }).First.ClickAsync();
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        }

        /// <summary>
        /// Ticks the "أوافق على الشروط والأحكام" box. The portal renders a MUI checkbox whose real
        /// input can be disabled/hidden, so we try the label, then the wrapper, then a forced check —
        /// and never hang the whole flow on it.
        /// </summary>
        private async Task AcceptTermsAsync(IPage page)
        {
            try
            {
                var label = page.GetByText("أوافق", new() { Exact = false }).First;
                if (await label.CountAsync() > 0 && await label.IsVisibleAsync())
                {
                    await label.ClickAsync(new() { Timeout = 5000 });
                    return;
                }
            }
            catch { /* fall through */ }

            try
            {
                var box = page.Locator("input[type=checkbox]:not([disabled])").First;
                if (await box.CountAsync() > 0)
                {
                    await box.CheckAsync(new() { Timeout = 5000 });
                    return;
                }
            }
            catch { /* fall through */ }

            try { await page.Locator("input[type=checkbox]").First.CheckAsync(new() { Force = true, Timeout = 5000 }); }
            catch { /* leave it — بدء الخدمة may still be clickable */ }
        }

        /// <summary>Saves a screenshot + HTML of the current page for offline debugging (Gov:Debug).</summary>
        private async Task DumpAsync(IPage page, string tag)
        {
            try
            {
                Directory.CreateDirectory(_debugPath);
                await page.ScreenshotAsync(new() { Path = Path.Combine(_debugPath, $"gov-{tag}.png"), FullPage = true });
                await File.WriteAllTextAsync(Path.Combine(_debugPath, $"gov-{tag}.html"), await page.ContentAsync());
            }
            catch { /* diagnostics only */ }
        }

        /// <summary>Clicks a button/link by its Arabic label, robust to it being a button or anchor.</summary>
        private static async Task ClickButtonAsync(IPage page, string text)
        {
            var byRole = page.GetByRole(AriaRole.Button, new() { Name = text });
            if (await byRole.CountAsync() > 0)
            {
                await byRole.First.ClickAsync();
                return;
            }
            await page.GetByText(text, new() { Exact = false }).First.ClickAsync();
        }

        private async Task<bool> SafeIsOtpAsync(IPage page)
        {
            if (page.IsClosed) return false;
            try { return await IsOtpChallengeAsync(page); } catch { return false; }
        }

        private async Task<bool> IsOtpChallengeAsync(IPage page)
        {
            try
            {
                if (await page.Locator(_otpSelector).First.IsVisibleAsync())
                    return true;
            }
            catch { /* selector not present */ }

            // Text fallback: the portal labels the code field with رمز/تحقق/OTP.
            foreach (var label in new[] { "رمز التحقق", "رمز التأكيد", "OTP", "verification code" })
            {
                try
                {
                    if (await page.GetByText(label, new() { Exact = false }).First.IsVisibleAsync())
                        return true;
                }
                catch { /* not present */ }
            }
            return false;
        }

        /// <summary>The portal wants bare digits — strip separators like "789-456-123".</summary>
        private static string DigitsOnly(string value) =>
            new(value.Where(char.IsDigit).ToArray());

        private static bool IsLoginPage(string url) =>
            url.Contains("login", StringComparison.OrdinalIgnoreCase) ||
            url.Contains("signin", StringComparison.OrdinalIgnoreCase) ||
            url.Contains("sso", StringComparison.OrdinalIgnoreCase);

        private static async Task<string> WaitFor(ILocator locator, string tag)
        {
            await locator.WaitForAsync(new() { State = WaitForSelectorState.Visible });
            return tag;
        }

        /// <summary>Reads the step-2 result cards: title line, unified-code chip, governorate.</summary>
        private static async Task<List<GovRegistryEntry>> ScrapeEntriesAsync(IPage page)
        {
            var entries = new List<GovRegistryEntry>();

            // Each card shows a long-digit unified code near a title line that contains the
            // owner/trade name; the governorate line starts with "محافظة".
            var chips = page.GetByText(new Regex(@"^\d{10,}$"));
            var count = await chips.CountAsync();
            for (var i = 0; i < count; i++)
            {
                var chip = chips.Nth(i);
                var card = chip.Locator(
                    "xpath=ancestor::*[self::div][.//text()[contains(., 'محافظة')] or .//text()[contains(., 'برقم')]][1]");

                string? title = null, governorate = null, opened = null;
                if (await card.CountAsync() > 0)
                {
                    var text = await card.First.InnerTextAsync();
                    var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    title = lines.FirstOrDefault(l => l.Contains("برقم") || l.Contains("سجل"));
                    governorate = lines.FirstOrDefault(l => l.StartsWith("محافظة"));
                    opened = lines.FirstOrDefault(l => l.Contains("تاريخ الافتتاح") || Regex.IsMatch(l, @"\d{4}"));
                }

                entries.Add(new GovRegistryEntry
                {
                    UnifiedCode = await chip.InnerTextAsync(),
                    Title = title,
                    Governorate = governorate,
                    OpenedOn = opened
                });
            }

            return entries;
        }
    }
}
