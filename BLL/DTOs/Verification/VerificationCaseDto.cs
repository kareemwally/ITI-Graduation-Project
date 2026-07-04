namespace BLL.DTOs.Verification
{
    /// <summary>API view of a verification case after a decision.</summary>
    public class VerificationCaseDto
    {
        public int Id { get; set; }
        public int FactoryId { get; set; }
        public string Status { get; set; } = null!;
        public string? Decision { get; set; }
        public int? ReviewerId { get; set; }
        public string? Notes { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? DecidedAt { get; set; }

        /// <summary>The factory's verification status after this decision (pending/verified/rejected).</summary>
        public string FactoryVerificationStatus { get; set; } = null!;

        // Government registry check (استعلام عن سجل تجاري)
        public string GovCheckStatus { get; set; } = "NotChecked";
        public DateTime? GovCheckedAt { get; set; }
        public int? GovCheckedByAdminId { get; set; }
        public string? GovReference { get; set; }
        /// <summary>JSON of the registry entries the check returned (when available).</summary>
        public string? GovPayload { get; set; }
        public string? GovNotes { get; set; }
    }
}
