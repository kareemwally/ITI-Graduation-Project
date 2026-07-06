# Deployment (GitHub Actions → MonsterASP.NET)

The workflow `.github/workflows/deploy.yml` builds the API and deploys it to MonsterASP on every
push to `main`. It reads all secrets from **GitHub repository secrets** — nothing sensitive lives in
the repo.

The app **auto-applies EF migrations on startup**, so a fresh production database builds its own
schema on the first run. No manual `ef database update` step is needed.

---

## Step 1 — Create the GitHub secrets

Repo → **Settings → Secrets and variables → Actions → New repository secret**. Create these.

### A) MonsterASP Web Deploy (from the MonsterASP control panel)
In MonsterASP: your website → **Web Deploy** (publish settings). Copy the values.

| Secret name | Value |
|---|---|
| `WEBSITE_NAME` | your site name, e.g. `site12345` |
| `SERVER_COMPUTER_NAME` | scheme + host + port **only**, e.g. `https://site12345.siteasp.net:8172` — do **not** append `/msdeploy.axd?site=...`; the deploy action adds that itself, and a full URL here causes `ERROR_USER_UNAUTHORIZED (401)` |
| `SERVER_USERNAME` | Web Deploy username |
| `SERVER_PASSWORD` | Web Deploy password |

### B) Application configuration
| Secret name | Value | Notes |
|---|---|---|
| `DB_CONNECTION` | your MonsterASP **SQL Server connection string** | from the MonsterASP DB panel |
| `JWT_SECRET_KEY` | a fresh random string ≥ 32 chars | generate: `openssl rand -base64 48` |
| `FRONTEND_URL` | the deployed Angular URL, e.g. `https://fayed.vercel.app` | **used for CORS** — must be exact |
| `CLOUDINARY_CLOUD_NAME` | `dkqksqklk` | |
| `CLOUDINARY_API_KEY` | `352828839813282` | |
| `CLOUDINARY_API_SECRET` | `LJ1wMtlmvAWmtTYFn9uxmrYGTvI` | |
| `ITI_GATEWAY_API_KEY` | `sbg_...` (your ITI student key) | |
| `EMAIL_USERNAME` | `6e42e76a8f0bf9` | Mailtrap (see caveat below) |
| `EMAIL_PASSWORD` | `2c4380cf9df83b` | Mailtrap |

That's it — 12 secrets. The workflow maps them into `appsettings.Production.json` at deploy time.

---

## Step 2 — Push to `main`

Pushing to `main` (or **Actions → Deploy to MonsterASP.NET → Run workflow**) builds, injects the
secrets, and deploys. On first run the app creates the whole schema on your MonsterASP database.

---

## How the config actually works

- The .NET app reads nested keys via `Section:Key`. In the workflow they are written into
  `appsettings.Production.json` (which merges over `appsettings.json` because IIS runs the app in the
  **Production** environment by default).
- Equivalent environment-variable form (if you ever set them on the host instead) uses `__`:
  `ConnectionStrings__DefaultConnection`, `Ai__ItiGateway__ApiKey`, `Cloudinary__ApiSecret`, etc.
- **Non-secret** config stays in `appsettings.json` and needs no secret:
  `Ai:Provider`, `Ai:SearchModel`, `Ai:ItiGateway:BaseUrl` + `Model`, `JwtSettings:Issuer/Audience/DurationInDays`,
  `EmailSettings:Server/Port/SenderEmail`, `ContractSettings:*`.

## Important gotchas ⚠️

1. **`ValidateOnStart`** — `JwtSettings`, `Cloudinary`, `EmailSettings`, `GeneralSettings`,
   `ContractSettings`, **and `PaymobSettings`** are all `[Required]`. If any is empty, **the app will
   not start**. `PaymobSettings` therefore ships with `placeholder` values in the workflow — keep
   them non-empty even if you don't use Paymob.
2. **Enable Paymob later:** set `PAYMOB_*` secrets, replace the `placeholder`s in the workflow, and
   add `PaymobSettings.UsePaymob = "true"` to the config block.
3. **Email (Mailtrap is a sandbox):** Mailtrap **captures** emails; it does **not** deliver them to
   real inboxes. Confirmation emails won't reach real users — you grab the link from the Mailtrap
   inbox. For real delivery, switch `EmailSettings:Server/Port` (in `appsettings.json`) and
   `EMAIL_USERNAME/PASSWORD` to a real SMTP (SendGrid, Brevo, Gmail SMTP, …).
4. **`ASPNETCORE_ENVIRONMENT`** — should be `Production` on MonsterASP (the IIS default). If your
   host sets it to something else, set it back to `Production` so `appsettings.Production.json`
   loads.
