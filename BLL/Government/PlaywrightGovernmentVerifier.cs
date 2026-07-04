using System.Text.RegularExpressions;
using DAL.Models.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Playwright;

namespace BLL.Government
{
    /// <summary>
    /// Drives the real استعلام عن سجل تجاري wizard on digital.gov.eg with a headless browser.
    ///
    /// Session model: the portal requires a citizen login with OTP, which cannot (and should not)
    /// be automated — so no credentials are stored. Instead an admin logs in ONCE through
    /// <see cref="CaptureSessionAsync"/> (headed browser, OTP on their phone) and the resulting
    /// cookies are persisted as a Playwright storage-state file that this verifier reuses until it
    /// expires. The wizard is driven only through step 2 (results); the payment step is never
    /// reached. Text/label locators are used so minor UI changes don't break the flow.
    /// </summary>
    public class PlaywrightGovernmentVerifier : IGovernmentRegistryVerifier
    {
        private readonly string _serviceUrl;
        private readonly string _storageStatePath;
        private readonly bool _headless;
        private readonly float _timeoutMs;

        public PlaywrightGovernmentVerifier(IConfiguration configuration)
        {
            _serviceUrl = configuration["Gov:ServiceUrl"]
                ?? "https://digital.gov.eg/categories/terms/%D8%A7%D8%B3%D8%AA%D8%B9%D9%84%D8%A7%D9%85-%D8%B9%D9%86-%D8%B3%D8%AC%D9%84-%D8%AA%D8%AC%D8%A7%D8%B1%D9%8A";
            _storageStatePath = configuration["Gov:StorageStatePath"]
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                "Fayed", "gov-session.json");
            _headless = !bool.TryParse(configuration["Gov:Headed"], out var headed) || !headed;
            _timeoutMs = float.TryParse(configuration["Gov:TimeoutSeconds"], out var s) ? s * 1000 : 60_000;
        }

        public string Name => "Playwright";

        public async Task<GovRegistryCheckResult> VerifyAsync(
            string? commercialRegistryNo, string? taxNo, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(commercialRegistryNo) && string.IsNullOrWhiteSpace(taxNo))
                return GovRegistryCheckResult.Failed("No registry or tax number to check.");

            if (!File.Exists(_storageStatePath))
                return GovRegistryCheckResult.Failed(
                    "No government session. An admin must capture one first: " +
                    "POST /api/verification/government/session/refresh (requires logging in with OTP).");

            try
            {
                using var playwright = await Playwright.CreateAsync();
                await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = _headless });
                await using var context = await browser.NewContextAsync(new()
                {
                    StorageStatePath = _storageStatePath,
                    Locale = "ar-EG"
                });
                var page = await context.NewPageAsync();
                page.SetDefaultTimeout(_timeoutMs);

                await page.GotoAsync(_serviceUrl, new() { WaitUntil = WaitUntilState.NetworkIdle });

                // Expired session → the portal bounces to the login screen.
                if (IsLoginPage(page.Url))
                    return GovRegistryCheckResult.Failed(
                        "Government session expired — capture a fresh one via session/refresh.");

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
                            "Government session expired — capture a fresh one via session/refresh.");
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
