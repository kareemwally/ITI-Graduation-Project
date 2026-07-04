# Fayed AI Features

Two AI capabilities, both built on a **provider-agnostic abstraction** so the underlying
model can be changed at any time from configuration — no code changes.

## Provider abstraction (`BLL/AI`)

```
IAiProvider            ← one implementation per vendor (GeminiAiProvider, ClaudeAiProvider, ...)
IAiProviderResolver    ← picks the active provider from config (Ai:Provider)
AiCompletionRequest    ← provider-neutral request (system prompt, user prompt, attachments, JSON hint)
IDocumentContentFetcher← downloads KYB documents (image/PDF) for multimodal analysis
```

Adding a new provider = add one class implementing `IAiProvider`, register it, done
(Open/Closed + Dependency Inversion). Business code only ever talks to `IAiProviderResolver`.

Registered providers: `ItiGateway` (default), `Gemini`, `Claude`.

### Switching providers

In `appsettings.json`:

```jsonc
"Ai": {
  "Provider": "ItiGateway",    // change to "Gemini" / "Claude" to switch — no code changes
  "ItiGateway": {
    "BaseUrl": "http://apiaccess.iti.net.eg/student", // OpenAI-compatible Chat Completions gateway
    "ApiKey": "<your ITI key>",
    "Model": "anthropic.claude-sonnet-4-6"
  },
  "Gemini": { "ApiKey": "...", "Model": "gemini-1.5-flash" },
  "Claude": { "ApiKey": "...", "Model": "claude-sonnet-4-6" }
}
```

Flip `Ai:Provider`, set the key, restart — everything (smart search + verification) runs on the
new provider.

### Model choice (ITI gateway)

The gateway exposes Bedrock models behind one key. Recommended:

| Feature | Model | Why |
|---|---|---|
| Verification (KYB) | `anthropic.claude-sonnet-4-6` | Multimodal — reads document images/PDFs — and very reliable structured JSON |
| Smart search | `anthropic.claude-sonnet-4-6` (or `anthropic.claude-haiku-4-5-20251001-v1:0` for lower cost/latency) | Text → JSON filters |

Verification **requires a vision-capable model**; text-only models (DeepSeek, gpt-oss, Llama)
cannot read the documents. A per-call `ModelOverride` on `AiCompletionRequest` lets a cheaper
model be used for search while verification stays on Sonnet, all through the same gateway.

## 1. Smart search

`POST /api/listings/smart-search` — body `{ "query": "عايز حديد خردة في القاهرة تحت ١٠ آلاف" }`

Flow: `AiSearchService` asks the active provider to turn the free-text prompt into structured
filters → `ListingManager.SearchListingsAsync` runs the query → `SmartSearchManager` records the
attempt in **`AISearchLogs`** (prompt, extracted filters, result count, top listing IDs, model
version) for analytics.

> Fixes the previous bug where the Gemini request URL was a malformed markdown link, which made
> every smart search silently return empty results.

## 2. AI factory verification (KYB)

Single-responsibility split: **verification endpoints only verify** (steps 1–6 of the journey);
**registration stores** (Cloudinary + DB); **admin approval unlocks trading**.

```
── AI verification (VerificationController) ────────────────────────────────────────────────
1. Extract   POST /api/verification/extract                 (anonymous, rate-limited; multipart:
             Files[] + optional declared fields)            <=5MB each, .PNG/.JPG/.PDF
             → bytes → AI gateway (vision model; PDFs rasterized to PNG pages)
             → extracted fields + mismatches JSON back to the frontend to display.
             Nothing is stored. Invalid size/extension → 400 JSON immediately.

── Registration (AuthController — owns all saving) ─────────────────────────────────────────
2. Register  POST /api/auth/register-factory                (multipart: account + factory data +
             the 4 KYB files + the extraction JSON from step 1)
             → KYB files uploaded to Cloudinary + Document rows saved
             → User + Factory saved with VerificationStatus = Pending
             → VerificationCase (UnderReview) opened with the AIVerificationResult attached
             Pending users can confirm email and log in — they just can't trade yet.

── Admin approval (VerificationController back-office) ─────────────────────────────────────
3. Review    GET  /api/verification/cases?status=UnderReview   (admin queue)
             GET  /api/verification/cases/{caseId}/ai-result   (what the AI found)
             GET  /api/documents/factories/{factoryId}          (the stored KYB documents)
4. Decide    POST /api/verification/cases/{caseId}/decision    (admin: Approved/Rejected + notes)
             Approved → factory becomes Verified and may sell/buy
             Rejected → factory stays locked out of trading
             Either way: case closes, AuditLog written.
5. Re-run    POST /api/verification/factories/{factoryId}/ai-run  (admin; over stored documents)

── Enforcement ─────────────────────────────────────────────────────────────────────────────
Creating a listing (sell) or placing an order (buy) throws 403 FactoryNotVerified unless the
factory's VerificationStatus is Verified.

── Government registry check (استعلام عن سجل تجاري) ────────────────────────────────────────
Pluggable port IGovernmentRegistryVerifier, selected via Gov:Verifier:
  - Stub (default)   → confirms numbers listed in Gov:KnownRegistryNumbers/KnownTaxNumbers —
                       lets demos run the full flow without the portal.
  - Playwright       → drives the real digital.gov.eg wizard headlessly with a captured citizen
                       session (no credentials stored — an admin logs in once WITH OTP via
                       POST /api/verification/government/session/refresh, which opens a headed
                       browser and persists the cookies). Prefers the tax-number search, scrapes
                       the step-2 results, and never reaches the payment step. Dev-machine only.
Admin endpoints:
  POST /api/verification/cases/{id}/government-check/auto   → run the configured verifier
  POST /api/verification/cases/{id}/government-check        → record a manual portal inquiry
Outcome lands on the case (GovCheckStatus Confirmed/NotFound/Mismatch/Failed + payload/notes),
shows in the review queue, and is included in the decision's audit payload.

── Document-history (renewal) gate ─────────────────────────────────────────────────────────
The model extracts registryRenewalDate / registryExpiryDate / taxCardExpiryDate (ISO,
Arabic-Indic digits converted); whether that history is acceptable is decided in code
(KybValidity), never by the LLM:
  - an expiry date before the verification date            → not acceptable (outdated history)
  - no printed expiry and the last renewal > 5 years old   → not acceptable (renewal cycle)
When triggered: recommendation is forced to reject, the response carries validityIssues with
human-readable reasons, and matching entries are merged into mismatches (so they persist on
the stored AIVerificationResult too).
```

- `AIVerificationResult` holds extracted fields, confidence score, mismatches, and an
  approve/review/reject recommendation + model version.
- The recommendation is **advisory**: it moves the case to `UnderReview`; the final
  approve/reject decision is a human officer action (the AI never auto-approves a factory).
- The result is 1..1 with `VerificationCase`; re-running replaces the previous AI result
  (delete-old/add-new) so each verification attempt's history is preserved.

## Notes

- AI/network failures are handled gracefully: smart search falls back to an empty filter set,
  verification returns a `502` with the provider error and never corrupts data.
- API keys are read from configuration / user-secrets — never commit real keys.
