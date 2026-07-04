using DAL.Models.Enums;

namespace BLL.DTOs.Verification
{
    /// <summary>
    /// An admin's manual record of a government registry inquiry (استعلام عن سجل تجاري)
    /// performed on digital.gov.eg.
    /// </summary>
    public class GovCheckRequest
    {
        /// <summary>Confirmed / NotFound / Mismatch (Failed is reserved for automated checks).</summary>
        public GovCheckStatus Status { get; set; }

        /// <summary>Portal receipt / inquiry reference (optional).</summary>
        public string? Reference { get; set; }

        public string? Notes { get; set; }
    }
}
