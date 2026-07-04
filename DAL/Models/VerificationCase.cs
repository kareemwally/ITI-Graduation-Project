using DAL.Models.Common;
using DAL.Models.Enums;

namespace DAL.Models
{
    /// <summary>
    /// A factory verification attempt. One per registration plus one per re-verification,
    /// preserving the review history over time.
    /// </summary>
    public class VerificationCase : BaseEntity
    {
        public int FactoryId { get; set; }
        public int? ReviewerId { get; set; }
        public VerificationCaseStatus Status { get; set; } = VerificationCaseStatus.Pending;
        public VerificationDecision? Decision { get; set; }
        public string? Notes { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? DecidedAt { get; set; }

        // Government registry check (استعلام عن سجل تجاري) — recorded by an admin from the
        // digital.gov.eg portal, or produced by the pluggable IGovernmentRegistryVerifier.
        public GovCheckStatus GovCheckStatus { get; set; } = GovCheckStatus.NotChecked;
        public DateTime? GovCheckedAt { get; set; }
        public int? GovCheckedByAdminId { get; set; }
        /// <summary>Portal receipt / inquiry reference for a manual check (optional).</summary>
        public string? GovReference { get; set; }
        /// <summary>JSON payload of the registry entries the check returned (optional).</summary>
        public string? GovPayload { get; set; }
        public string? GovNotes { get; set; }

        // Navigation
        public Factory Factory { get; set; } = null!;
        public User? Reviewer { get; set; }
        public AIVerificationResult? AIVerificationResult { get; set; }
    }
}
