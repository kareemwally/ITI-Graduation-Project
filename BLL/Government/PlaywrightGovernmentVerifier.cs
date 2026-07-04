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
        private readonly string? _username;
        private readonly string? _password;
        private readonly string _usernameSelector;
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

            _username = configuration["Gov:Username"];
            _password = configuration["Gov:Password"];
            _usernameSelector = configuration["Gov:UsernameSelector"]
                ?? "input[name='username'], input[name='nationalId'], input[type='tel'], input[type='text']:not([type='password'])";
            _passwordSelector = configuration["Gov:PasswordSelector"] ?? "input[type='password']";
            _submitSelector = configuration["Gov:SubmitSelector"] ?? "button[type='submit']";
            _otpSelector = configuration["Gov:OtpSelector"]
                ?? "input[name='otp'], input[autocomplete='one-time-code'], input[name='code']";
        }

        public string Name => "Playwright";

        private bool HasCredentials => !string.IsNullOrWhiteSpace(_username) && !string.IsNullOrWhiteSpace(_password);

        public async Task<GovRegistryCheckResult> VerifyAsync(
            string? commercialRegistryNo, string? taxNo, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(commercialRegistryNo) && string.IsNullOrWhiteSpace(taxNo))
                return GovRegistryCheckResult.Failed("No registry or tax number to check.");

            if (!File.Exists(_storageStatePath) && !HasCredentials)
                return GovRegistryCheckResult.Failed(
                    "No government session and no credentials configured. Set Gov:Username / Gov:Password " +
                    "(user-secrets), or capture a session once via POST /api/verification/government/session/refresh.");

            try
            {
                using var playwright = await Playwright.CreateAsync();
                await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = _headless });

                // Start from the cached session when we have one; otherwise a clean context we'll
                // authenticate with credentials.
                var contextOptions = new BrowserNewContextOptions { Locale = "ar-EG" };
                if (File.Exists(_storageStatePath))
                    contextOptions.StorageStatePath = _storageStatePath;

                await using var context = await browser.NewContextAsync(contextOptions);
                var page = await context.NewPageAsync();
                page.SetDefaultTimeout(_timeoutMs);

                await page.GotoAsync(_serviceUrl, new() { WaitUntil = WaitUntilState.NetworkIdle });

                // If the cached session is missing/expired the portal shows the login screen —
                // refresh it with the stored credentials (and persist the new session).
                if (IsLoginPage(page.Url) || await HasPasswordFieldAsync(page))
                {
                    var authError = await RefreshWithCredentialsAsync(context, page, cancellationToken);
                    if (authError is not null)
                        return GovRegistryCheckResult.Failed(authError);

                    await page.GotoAsync(_serviceUrl, new() { WaitUntil = WaitUntilState.NetworkIdle });
                    if (IsLoginPage(page.Url))
                        return GovRegistryCheckResult.Failed(
                            "Still not authenticated after credential login — the portal may require OTP for this session.");
                }

                // Terms page: tick "أوافق على الشروط والأحكام" and press "بدء الخدمة".
                var agree = page.Locator("input[type=checkbox]").First;
                if (await agree.IsVisibleAsync())
                    await agree.CheckAsync();
                var start = page.GetByText("بدء الخدمة", new() { Exact = false }).First;
                if (await start.IsVisibleAsync())
                {
                    await start.ClickAsync();
                    await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
                    if (IsLoginPage(page.Url))
                        return GovRegistryCheckResult.Failed(
                            "Government session expired mid-flow — retry, or capture a fresh session via session/refresh.");
                }

                // Step 1: prefer the tax-number search (the unified-code search is unreliable on
                // the portal), fall back to the registry-number search.
                string number;
                if (!string.IsNullOrWhiteSpace(taxNo))
                {
                    await page.GetByText("البحث بالرقم الضريبي").ClickAsync();
                    number = DigitsOnly(taxNo);
                }
                else
                {
                    await page.GetByText("البحث برقم السجل التجاري").ClickAsync();
                    number = DigitsOnly(commercialRegistryNo!);
                }

                var input = page.Locator("input[type=text], input:not([type])").First;
                await input.FillAsync(number);
                await page.GetByText("التالي", new() { Exact = false }).First.ClickAsync();

                // Step 2: either result cards (each carrying a unified-code chip), an error toast
                // ("لقد حدث خطأ"), or a no-results message.
                var resultChip = page.GetByText("الرقم الموحد للسجل التجارى").First;
                var errorToast = page.GetByText("لقد حدث خطأ").First;

                var winner = await Task.WhenAny(
                    WaitFor(resultChip, "results"),
                    WaitFor(errorToast, "error"),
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
                                : "The portal reached the results step but no entries could be read."
                        };

                    case "error":
                        return GovRegistryCheckResult.Failed(
                            "The government portal reported an error for this inquiry (لقد حدث خطأ). " +
                            "This can mean an invalid number or a temporary portal issue — retry or check manually.");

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
                       "(Gov:Username / Gov:Password). Capture a session via session/refresh.";

            // Make sure we're on the login page.
            if (!IsLoginPage(page.Url) && !await HasPasswordFieldAsync(page))
                await page.GotoAsync(_loginUrl, new() { WaitUntil = WaitUntilState.NetworkIdle });

            try
            {
                await page.Locator(_usernameSelector).First.FillAsync(_username!);
                await page.Locator(_passwordSelector).First.FillAsync(_password!);
                await page.Locator(_submitSelector).First.ClickAsync();
                await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
            }
            catch (Exception ex)
            {
                return "Could not drive the government login form (selectors may need updating for " +
                       $"the live site — set Gov:UsernameSelector / Gov:PasswordSelector / Gov:SubmitSelector): {ex.Message}";
            }

            // The portal may still challenge a fresh (untrusted-device) login with OTP.
            if (await IsOtpChallengeAsync(page))
                return "The government portal requested an OTP for this login. A headless login " +
                       "cannot complete it — run POST /api/verification/government/session/refresh once " +
                       "(headed, enter the OTP) to seed a trusted session; credential refresh then works after.";

            if (IsLoginPage(page.Url) || await HasPasswordFieldAsync(page))
                return "Government login failed — check Gov:Username / Gov:Password (or the login page changed).";

            // Success: persist the trusted-device cookies so the next check skips login entirely.
            Directory.CreateDirectory(Path.GetDirectoryName(_storageStatePath)!);
            await context.StorageStateAsync(new() { Path = _storageStatePath });
            return null;
        }

        private async Task<bool> HasPasswordFieldAsync(IPage page)
        {
            try { return await page.Locator(_passwordSelector).First.IsVisibleAsync(); }
            catch { return false; }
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
