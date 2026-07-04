using BLL.DTOs.Common;
using BLL.DTOs.Verification;
using DAL.Models.Enums;
using Microsoft.AspNetCore.Http;

namespace BLL.Managers.Verification
{
    /// <summary>
    /// AI-assisted KYB (Know-Your-Business) verification for factories, wired to the registration
    /// flow: an applicant extracts (anonymously) before registering; registration holds the
    /// documents pending; an admin reviews and decides, which completes (or rejects) the
    /// registration.
    /// </summary>
    public interface IVerificationManager
    {
        /// <summary>
        /// Pre-registration step: validates the uploaded documents (size + extension), sends their
        /// bytes straight to the AI gateway, and returns the extracted data (with mismatches
        /// against any declared data included in the request). Nothing is stored. Anonymous.
        /// </summary>
        Task<BaseResponse<KybExtractionResultDto>> ExtractFromUploadAsync(
            KybExtractRequest request, CancellationToken cancellationToken = default);

        /// <summary>Admin: re-runs an AI analysis over a factory's permanently stored documents.</summary>
        Task<BaseResponse<AiVerificationResultDto>> RunAiVerificationAsync(int factoryId);

        /// <summary>Returns the AI result stored for a given verification case, if any.</summary>
        Task<BaseResponse<AiVerificationResultDto>> GetResultByCaseAsync(int verificationCaseId);

        /// <summary>Admin: lists verification cases, optionally filtered by status (e.g. UnderReview).</summary>
        Task<IReadOnlyList<VerificationCaseDto>> ListCasesAsync(string? status = null);

        /// <summary>
        /// Admin: runs the configured government registry verifier (استعلام عن سجل تجاري) with the
        /// case's declared registry/tax numbers and stores the outcome on the case.
        /// </summary>
        Task<BaseResponse<VerificationCaseDto>> RunGovernmentCheckAsync(
            int verificationCaseId, int adminId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Admin: records the outcome of a government registry inquiry performed manually on
        /// digital.gov.eg (status + optional receipt reference and notes).
        /// </summary>
        Task<BaseResponse<VerificationCaseDto>> RecordGovernmentCheckAsync(
            int verificationCaseId, int adminId, GovCheckRequest request);

        /// <summary>
        /// Records a human officer's final decision: closes the case, sets the factory's
        /// verification status (Verified factories may trade), and writes an audit log entry.
        /// The documents themselves were already stored by the registration flow.
        /// </summary>
        Task<BaseResponse<VerificationCaseDto>> DecideCaseAsync(
            int verificationCaseId, int reviewerId, VerificationDecision decision, string? notes);
    }
}
