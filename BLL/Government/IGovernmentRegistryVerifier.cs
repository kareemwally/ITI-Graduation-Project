using DAL.Models.Enums;

namespace BLL.Government
{
    /// <summary>
    /// Port for checking a commercial registry against the government source
    /// (استعلام عن سجل تجاري on digital.gov.eg). Implementations are swappable from
    /// configuration (Gov:Verifier) — a stub for demos/tests, a Playwright-driven
    /// browser session for real checks, or a future official API integration.
    /// </summary>
    public interface IGovernmentRegistryVerifier
    {
        /// <summary>Stable key used to select this verifier from configuration.</summary>
        string Name { get; }

        /// <summary>
        /// Looks the company up by tax number (preferred — most reliable on the portal) and/or
        /// commercial registry number. Never throws: failures come back as
        /// <see cref="GovCheckStatus.Failed"/> with a human-readable message.
        /// </summary>
        Task<GovRegistryCheckResult> VerifyAsync(
            string? commercialRegistryNo, string? taxNo, CancellationToken cancellationToken = default);
    }

    /// <summary>Outcome of a government registry lookup.</summary>
    public class GovRegistryCheckResult
    {
        public GovCheckStatus Status { get; set; } = GovCheckStatus.Failed;

        /// <summary>Registry entries the portal returned (empty for NotFound/Failed).</summary>
        public List<GovRegistryEntry> Entries { get; set; } = new();

        /// <summary>Human-readable outcome description (e.g. why a check failed).</summary>
        public string Message { get; set; } = string.Empty;

        public static GovRegistryCheckResult Failed(string message) =>
            new() { Status = GovCheckStatus.Failed, Message = message };
    }

    /// <summary>One registry entry as shown on the portal's results step.</summary>
    public class GovRegistryEntry
    {
        /// <summary>الرقم الموحد للسجل التجاري.</summary>
        public string? UnifiedCode { get; set; }

        /// <summary>Owner / trade name line as printed on the portal.</summary>
        public string? Title { get; set; }

        /// <summary>محافظة.</summary>
        public string? Governorate { get; set; }

        /// <summary>تاريخ الافتتاح.</summary>
        public string? OpenedOn { get; set; }
    }
}
