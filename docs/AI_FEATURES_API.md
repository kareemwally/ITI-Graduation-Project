# Fayed API — AI Features Reference (for Frontend / Angular)

Integration guide for the two AI features: **KYB Verification** and **Smart Search**.
Everything here is verified against the running API.

---

## 1. Conventions (read first)

### Base URL
```
Local:  http://localhost:5194   (https://localhost:7282)
```
All paths below are relative to the base URL.

### Response envelope — `BaseResponse<T>`
**Most** endpoints wrap their payload in this envelope:
```jsonc
{
  "statusCode": 200,          // mirrors the HTTP status
  "isSuccess": true,
  "message": "….",            // human message (often Arabic) — safe to show
  "errors": null,             // string[] on failure, else null
  "data": { … }               // the actual payload (T); null on failure
}
```
> ⚠️ **Two exceptions that are NOT wrapped** (they return the raw value):
> - `GET /api/verification/cases` → returns a **raw array** `VerificationCaseDto[]`.
>
> Everything else in this doc returns `BaseResponse<T>`. Each endpoint states its `data` type.

### Auth
- JWT Bearer. Send `Authorization: Bearer <token>` on protected endpoints.
- Roles: **`Admin`** (back-office) and **`Factory`** (a registered company owner).
- Get a token from `POST /api/auth/login` (see §2).

### Enums are strings
Enums serialize/accept **names**, not numbers: `"Approved"`, `"Published"`, `"Scrap"` (not `0/1/2`). See §6.

### ⚠️ `extractedFields` and `mismatches` are JSON **strings**
On the verification payloads, `extractedFields` and `mismatches` are **stringified JSON**, not objects.
You must `JSON.parse()` them:
```ts
const fields = JSON.parse(res.data.extractedFields);   // → { legalName, … }
const mismatches = res.data.mismatches ? JSON.parse(res.data.mismatches) : [];
```

---

## 2. Authentication

### `POST /api/auth/login`
**Body** (`application/json`)
```json
{ "email": "factory@test.com", "password": "Factory@2026" }
```
**200 → `BaseResponse<LoginResponseDto>`**
```json
{
  "statusCode": 200, "isSuccess": true, "message": "…", "errors": null,
  "data": {
    "token": "eyJhbGciOi…",
    "expiresOn": "2026-07-12T22:00:00Z",
    "userName": "factory",
    "email": "factory@test.com"
  }
}
```
Notes: login requires a **confirmed email**. A newly registered factory must confirm via the link
emailed to them before logging in.

---

## 3. AI KYB Verification

### The journey
```
1) Applicant uploads KYB docs        → POST /api/verification/extract        (anonymous)
   → AI reads them, returns extracted fields + mismatches. NOTHING is stored.
2) If the data looks right, applicant → POST /api/auth/register-factory       (anonymous, multipart)
   registers, re-sending the docs +     → files go to Cloudinary, User+Factory saved as "Pending",
   the extraction JSON from step 1.        a verification case opens for the admin.
3) Applicant confirms email, logs in. Status is "Pending" — can log in, but cannot sell/buy yet.
4) Admin reviews & decides            → GET/POST /api/verification/…          (Admin)
   Approved → factory "Verified" → may trade.  Rejected → stays locked.
```

---

### 3.1 `POST /api/verification/extract`  ⭐ the core AI step
Anonymous · `multipart/form-data` · **rate-limited to 5 requests/minute per IP** (→ `429` beyond).

**Form fields**
| field | type | required | notes |
|---|---|---|---|
| `Files` | file[] | ✅ | 1–5 files. Each **≤ 5 MB**, extension **`.png` `.jpg` `.jpeg` `.pdf`** |
| `LegalName` | string | optional | declared data — enables mismatch detection |
| `CommercialRegistryNo` | string | optional | |
| `TaxCardNo` | string | optional | |
| `Address` | string | optional | |
| `Sector` | string | optional | |
| `OwnerName` | string | optional | |
| `NationalId` | string | optional | |

**200 → `BaseResponse<KybExtractionResultDto>`**
```jsonc
{
  "statusCode": 200, "isSuccess": true, "message": "KYB documents analyzed.", "errors": null,
  "data": {
    "extractedFields": "{ \"legalName\": \"Nile Steel Recycling Co\", … }",  // JSON STRING — parse it
    "confidenceScore": 0.97,                 // 0.000–1.000
    "mismatches": null,                       // JSON STRING array, or null when all matches
    "recommendation": "approve",              // approve | review | reject (advisory)
    "validityIssues": [],                     // string[]; non-empty ⇒ recommendation forced to reject
    "modelVersion": "anthropic.claude-opus-4-7",
    "files": [ { "fileName": "cr.png", "contentType": "image/png", "sizeBytes": 17608 } ]
  }
}
```

`extractedFields` (after `JSON.parse`) — all keys, `null` when unreadable:
```jsonc
{
  "legalName": "Nile Steel Recycling Co",
  "commercialRegistryNo": "123456",
  "taxCardNo": "789-456-123",
  "address": "14 El-Sawah St, El-Marg, Cairo",
  "governorate": "Cairo",
  "sector": "Metal scrap trading",
  "ownerName": "Ahmed Mohamed Hassan",
  "nationalId": "29001011200345",
  "establishmentDate": "2019-03-12",         // ISO yyyy-MM-dd
  "capital": "500000 EGP",
  "registryRenewalDate": "2025-03-15",
  "registryExpiryDate": "2030-03-15",
  "taxCardExpiryDate": null
}
```

`mismatches` (after `JSON.parse`, when present):
```json
[ { "field": "commercialRegistryNo", "declared": "123456", "found": "654321" } ]
```

**Error responses**
| HTTP | when | body (`message`) |
|---|---|---|
| `400` | empty / too big / wrong extension | e.g. `"Unsupported file type '.txt' for 'x.txt'. Allowed: .PNG, .JPG, .PDF."` |
| `400` | no files | `"At least one KYB document is required."` |
| `429` | > 5 requests/min from this IP | (empty) |
| `502` | AI gateway failure | `"AI verification failed: …"` |

**How the frontend uses it:** show the parsed `extractedFields` for the user to review; surface
`mismatches` and `validityIssues` as warnings; if `validityIssues` is non-empty or `recommendation`
is `"reject"`, you may block the “proceed to register” button.

---

### 3.2 `POST /api/auth/register-factory`  (completes the flow)
Anonymous · `multipart/form-data`. Re-send the same documents **plus** the extraction JSON from 3.1.

**Form fields**
| field | type | notes |
|---|---|---|
| `Email`, `Password`, `Name`, `NationalId` | string | account |
| `FactoryName`, `Address`, `Sector`, `CommercialRegistryNo`, `TaxCardNo` | string | company |
| `CommercialRegistryFile`, `TaxCardFile`, `NationalIdFile`, `SelfieWithIdFile` | file | the 4 KYB docs |
| `ExtractedFields` | string | the `extractedFields` string from 3.1 |
| `ConfidenceScore` | number | from 3.1 |
| `Mismatches` | string | from 3.1 (optional) |
| `Recommendation` | string | from 3.1 |
| `ModelVersion` | string | from 3.1 |

**200 → `BaseResponse`** (no `data`)
```json
{ "statusCode": 200, "isSuccess": true,
  "message": "تم تسجيل طلب المصنع بنجاح، يرجى مراجعة بريدك الإلكتروني لتفعيل الحساب. سيتم مراجعة مستنداتك من قبل الإدارة.",
  "errors": null }
```
Then the applicant confirms their email (link) and can log in as a **Pending** factory.

---

### 3.3 `GET /api/verification/cases?status=UnderReview`  (Admin)
Lists verification cases. `status` optional: `Pending | UnderReview | Decided`.

**200 → RAW ARRAY** `VerificationCaseDto[]` (⚠️ not wrapped in `BaseResponse`)
```json
[
  {
    "id": 3, "factoryId": 1, "status": "UnderReview",
    "decision": null, "reviewerId": null, "notes": null,
    "createdAt": "2026-07-05T…", "decidedAt": null,
    "factoryVerificationStatus": ""
  }
]
```

### 3.4 `GET /api/verification/cases/{caseId}/ai-result`  (Admin)
**200 → `BaseResponse<AiVerificationResultDto>`**
```jsonc
{
  "statusCode": 200, "isSuccess": true, "message": "…", "errors": null,
  "data": {
    "id": 1, "verificationCaseId": 3, "factoryId": 1,
    "extractedFields": "{ … }",      // JSON string
    "confidenceScore": 0.97,
    "mismatches": null,               // JSON string or null
    "recommendation": "approve",
    "modelVersion": "anthropic.claude-opus-4-7",
    "createdAt": "2026-07-05T…"
  }
}
```
`404` when the case has no AI result.

### 3.5 `POST /api/verification/factories/{factoryId}/ai-run`  (Admin)
Re-runs the AI over the factory's **stored** documents. Same `data` shape as 3.4. `400` if the
factory has no stored documents; `502` on gateway failure.

### 3.6 `POST /api/verification/cases/{caseId}/decision`  (Admin) — the binding step
**Body** (`application/json`)
```json
{ "decision": "Approved", "notes": "AI ok, documents check out" }
```
`decision`: `"Approved"` or `"Rejected"` (string). `notes` optional.

**200 → `BaseResponse<VerificationCaseDto>`**
```json
{
  "statusCode": 200, "isSuccess": true, "message": "Verification decision recorded.", "errors": null,
  "data": {
    "id": 3, "factoryId": 1, "status": "Decided", "decision": "Approved",
    "reviewerId": 1, "notes": "AI ok, documents check out",
    "createdAt": "…", "decidedAt": "…",
    "factoryVerificationStatus": "verified"
  }
}
```
Effect: **Approved** → factory `Verified` (may now sell/buy). **Rejected** → stays locked.

---

### 3.7 The trading gate (consequence of verification)
Creating a listing (`POST /api/listings`) or placing an order (`POST /api/orders`) with a factory
that is **not `Verified`** returns:
```
403  { "statusCode": 403, "isSuccess": false,
       "message": "لا يمكنك البيع أو الشراء قبل اعتماد حسابك من الإدارة…", "errors": [] }
```
Handle `403` by telling the user their account is still pending admin approval.

---

## 4. Smart Search

### `POST /api/listings/smart-search`
Anonymous. A buyer types a free-text prompt (Arabic or English); the AI turns it into structured
filters, runs the classic published-listings search, and logs the attempt.

**Body** (`application/json`)
```json
{ "query": "I want scrap iron in Cairo under 10000 EGP, at least 50 tons" }
```

**200 → `BaseResponse<PagedResult<ListingDto>>`**
```jsonc
{
  "statusCode": 200, "isSuccess": true, "message": "تم تنفيذ البحث الذكي بنجاح.", "errors": null,
  "data": {
    "items": [
      {
        "id": 12, "factoryAddress": "14 El-Sawah St, Cairo", "categoryName": "Steel Scrap",
        "title": "Steel scrap batch", "materialType": "Steel",
        "materialCondition": "Scrap",           // enum string
        "quantity": 200, "measureUnit": "ton",
        "minPrice": 9000, "maxPrice": 9500,
        "status": "Published",                   // enum string
        "createdAt": "…", "publishedAt": "…", "expiryDate": "…"
      }
    ],
    "page": 1, "pageSize": 9, "totalCount": 1, "totalPages": 1
  }
}
```
`400` when `query` is blank (`"مطلوب نص للبحث."`). If the AI/gateway fails it degrades gracefully
(returns latest listings rather than erroring).

**What the AI extracts** (for your awareness — it happens server-side and is stored in `AISearchLogs`):
`{ CategoryId, Location, MinQuantity, MaxQuantity, MinPrice, MaxPrice }`. Example: the query above →
`{ CategoryId: 2, Location: "Cairo", MinQuantity: 50, MaxPrice: 10000 }`.
Category mapping: **Plastic = 1, Metal/Iron = 2, Paper/Carton = 3**.

---

## 5. Enums reference (all serialized as strings)

| Enum | Values |
|---|---|
| `recommendation` (extract/ai-result) | `approve` · `review` · `reject` *(lower-case)* |
| Verification `decision` (input) | `Approved` · `Rejected` |
| case `status` | `Pending` · `UnderReview` · `Decided` |
| `factoryVerificationStatus` | `pending` · `verified` · `rejected` *(lower-case)* |
| `materialCondition` (ListingDto) | `New` · `Used` · `Scrap` · `ByProduct` |
| listing `status` (ListingDto) | `Draft` · `PendingApproval` · `Published` · `Rejected` · `Sold` · `Expired` |

---

## 6. Angular integration snippets

### Smart search
```ts
search(query: string) {
  return this.http.post<BaseResponse<PagedResult<ListingDto>>>(
    `${this.base}/api/listings/smart-search`, { query });
}
```

### Extract (multipart)
```ts
extract(files: File[], declared?: Partial<DeclaredKyb>) {
  const form = new FormData();
  files.forEach(f => form.append('Files', f, f.name));
  if (declared?.legalName)            form.append('LegalName', declared.legalName);
  if (declared?.commercialRegistryNo) form.append('CommercialRegistryNo', declared.commercialRegistryNo);
  // …other optional declared fields…
  return this.http.post<BaseResponse<KybExtractionResult>>(
    `${this.base}/api/verification/extract`, form);
}

// consuming it:
this.extract(files, declared).subscribe(res => {
  const fields = JSON.parse(res.data.extractedFields);
  const issues = res.data.validityIssues;         // string[]
  const canProceed = res.data.recommendation !== 'reject' && issues.length === 0;
});
```

### Admin decision (enum as string)
```ts
decide(caseId: number, decision: 'Approved' | 'Rejected', notes?: string) {
  return this.http.post<BaseResponse<VerificationCaseDto>>(
    `${this.base}/api/verification/cases/${caseId}/decision`,
    { decision, notes },
    { headers: { Authorization: `Bearer ${this.token}` } });
}
```

### Handling the two envelope exceptions
```ts
// cases list returns a RAW array, not BaseResponse:
listCases(status?: string) {
  const url = `${this.base}/api/verification/cases` + (status ? `?status=${status}` : '');
  return this.http.get<VerificationCaseDto[]>(url,
    { headers: { Authorization: `Bearer ${this.token}` } });
}
```

---

## 7. Quick status-code cheat sheet

| code | meaning |
|---|---|
| `200` | success (`isSuccess: true`, payload in `data`) |
| `201` | created |
| `400` | validation error (`errors[]` populated) |
| `401` | missing/invalid token on a protected endpoint |
| `403` | authenticated but not allowed (e.g. Pending factory trying to trade) |
| `404` | not found |
| `429` | rate-limited (extract: >5/min per IP) |
| `502` | upstream AI gateway failure |
