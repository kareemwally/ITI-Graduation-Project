using Microsoft.AspNetCore.Http;

namespace BLL.DTOs.Verification
{
    /// <summary>
    /// multipart/form-data body for the pre-registration KYB extract step: the documents to
    /// analyze plus (optionally) the data the applicant typed into the registration form, so the
    /// model can cross-check declared vs. found and report mismatches.
    /// Anonymous — at this stage the applicant has no account yet.
    /// </summary>
    public class KybExtractRequest
    {
        public List<IFormFile> Files { get; set; } = new();

        // Optional self-declared data for mismatch detection.
        public string? LegalName { get; set; }
        public string? CommercialRegistryNo { get; set; }
        public string? TaxCardNo { get; set; }
        public string? Address { get; set; }
        public string? Sector { get; set; }
        public string? OwnerName { get; set; }
        public string? NationalId { get; set; }
    }
}
