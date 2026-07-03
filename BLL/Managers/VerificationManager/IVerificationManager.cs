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

        /// <summary>Admin: lists the pending (held) documents attached to a case's factory.</summary>
        Task<BaseResponse<IReadOnlyList<PendingDocumentDto>>> GetPendingDocumentsAsync(int verificationCaseId);

        /// <summary>Admin: returns a pending document's bytes so it can be viewed in the review UI.</summary>
        Task<BaseResponse<PendingDocumentFileDto>> GetPendingDocumentContentAsync(int pendingDocumentId);

        /// <summary>
        /// Records a human officer's final decision. Approval completes the registration: the held
        /// documents are moved to permanent storage (Cloudinary) and recorded as Document rows;
        /// rejection discards them. Either way the case closes, the factory's verification status
        /// is set, and an audit log entry is written.
        /// </summary>
        Task<BaseResponse<VerificationCaseDto>> DecideCaseAsync(
            int verificationCaseId, int reviewerId, VerificationDecision decision, string? notes);
    }
}
