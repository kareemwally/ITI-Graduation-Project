namespace BLL.DTOs.Verification
{
    /// <summary>
    /// Result of the pre-registration extraction step: what the AI gateway read from the uploaded
    /// KYB documents. Returned to the frontend for the applicant to review before registering.
    /// </summary>
    public class KybExtractionResultDto
    {
        /// <summary>JSON object of fields the model read from the documents.</summary>
        public string ExtractedFields { get; set; } = "{}";

        /// <summary>Model confidence in the extraction/match, 0.000 – 1.000.</summary>
        public decimal ConfidenceScore { get; set; }

        /// <summary>JSON array of detected conflicts between declared data and the documents (nullable).</summary>
        public string? Mismatches { get; set; }

        /// <summary>approve / review / reject (advisory only).</summary>
        public string Recommendation { get; set; } = null!;

        /// <summary>
        /// Deterministic document-history failures (e.g. an expired commercial registry whose
        /// renewal predates the verification date). Empty when the history is acceptable; when
        /// present the recommendation is forced to reject.
        /// </summary>
        public IReadOnlyList<string> ValidityIssues { get; set; } = Array.Empty<string>();

        public string ModelVersion { get; set; } = null!;

        /// <summary>Echo of the files analyzed, so the frontend can re-send the same set on confirm.</summary>
        public IReadOnlyList<AnalyzedFileDto> Files { get; set; } = Array.Empty<AnalyzedFileDto>();
    }

    /// <summary>Lightweight echo of one analyzed upload (no bytes — purely informational).</summary>
    public class AnalyzedFileDto
    {
        public string FileName { get; set; } = null!;
        public string ContentType { get; set; } = null!;
        public long SizeBytes { get; set; }
    }
}
