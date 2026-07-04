

using Microsoft.AspNetCore.Http;

namespace BLL.DTOs.Authentication
{
    public class FayedRegisterFactoryRequest
    {
        public string Email { get; set; } = null!;
        public string Password { get; set; } = null!;
        public string Name { get; set; } = null!;
        public string NationalId { get; set; } = null!;
        public string FactoryName { get; set; } = null!;
        public string Address { get; set; } = null!;
        public string Sector { get; set; } = null!;
        public IFormFile CommercialRegistryFile { get; set; } = null!;
        public IFormFile TaxCardFile { get; set; } = null!;
        public IFormFile NationalIdFile { get; set; } = null!;
        public IFormFile SelfieWithIdFile { get; set; } = null!;
        public string CommercialRegistryNo { get; set; } = null!;
        public string TaxCardNo { get; set; } = null!;

        // ── AI extraction result from the pre-registration extract step ────────────────────
        // The frontend passes back what /api/verification/extract returned, so the
        // verification case opens with the AI analysis already attached for the admin review.
        public string? ExtractedFields { get; set; }
        public decimal? ConfidenceScore { get; set; }
        public string? Mismatches { get; set; }
        public string? Recommendation { get; set; }
        public string? ModelVersion { get; set; }
    }

    

   
}
