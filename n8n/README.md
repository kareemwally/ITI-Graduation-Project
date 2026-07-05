# n8n — Government registry check

Offloads the fragile, browser-and-geo-bound `استعلام عن سجل تجاري` check to an n8n workflow, so
the API stays clean and deployable anywhere. The API calls this workflow via
`N8nGovernmentVerifier` (`Gov:Verifier=N8n`).

## Contract

```
POST {webhook}
  { "commercialRegistryNo": "111300600019426", "taxNo": "340494352" }

200
  { "status": "Confirmed | NotFound | Mismatch | Failed",
    "message": "...",
    "entries": [ { "unifiedCode","title","governorate","openedOn" } ] }
```

## Files

- `fayed-gov-check.workflow.json` — import this into n8n (Workflows → Import from File).
  Nodes: **Webhook (POST /gov-check)** → **Code (Puppeteer)** → **Respond to Webhook**.
- `gov-check.puppeteer.js` — the automation the Code node runs (edit here, then re-embed).

## Requirements (important)

The Code node uses Puppeteer, which **n8n Cloud cannot run** (sandboxed Code node + no browser).
Run this on a **self-hosted n8n** that:

1. can require Puppeteer in a Code node — install `puppeteer` and set env
   `NODE_FUNCTION_ALLOW_EXTERNAL=puppeteer`;
2. **has an Egyptian IP** — `digital.gov.eg` geo-blocks foreign IPs (a foreign VPN/host won't even
   load the site);
3. provides the login credentials as env vars `GOV_MOBILE` and `GOV_PASSWORD`.

## Wire it to the API

```
dotnet user-secrets set "Gov:Verifier" "N8n" --project Fayed-API
dotnet user-secrets set "Gov:N8nWebhookUrl" "https://<your-n8n>/webhook/gov-check" --project Fayed-API
# optional shared secret, sent as Authorization: Bearer:
dotnet user-secrets set "Gov:N8nApiKey" "<secret>" --project Fayed-API
```

Then `POST /api/verification/cases/{id}/government-check/auto` runs the workflow and stores the result.

## Status

- API ↔ webhook contract: **verified** against a mock (Confirmed and NotFound both flow through and
  persist on the verification case).
- The Puppeteer flow mirrors the proven `PlaywrightGovernmentVerifier` (two-step Keycloak login,
  popup→opener session handshake, DispatchEvent clicks, tax-number search, `لقد حدث خطأ`→NotFound).
  It still needs a live run from an **Egyptian-IP self-hosted n8n** — selectors may want a minor tweak
  under Puppeteer vs Playwright.
