using BLL.DTOs.Common;
using BLL.DTOs.Verification;
using BLL.Managers.Verification;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;

namespace Fayed_API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class VerificationController : ControllerBase
    {
        private readonly IVerificationManager _verificationManager;

        public VerificationController(IVerificationManager verificationManager)
        {
            _verificationManager = verificationManager;
        }

        // ── Applicant (pre-registration) ───────────────────────────────────────────────────────

        // Step 1 of registration: the applicant uploads their KYB documents (optionally together
        // with the data they typed into the form). Size (<=5MB) and extension (.PNG/.JPG/.PDF) are
        // validated, the bytes go to the AI gateway, and the extracted fields + mismatches come
        // back for the applicant to review. Nothing is stored. Anonymous by design (no account
        // exists yet), so it is rate limited to protect the AI budget.
        [HttpPost("extract")]
        [AllowAnonymous]
        [EnableRateLimiting("ai-extract")]
        [RequestSizeLimit(30_000_000)] // a few 5 MB docs in one request
        public async Task<IActionResult> ExtractFromUpload(
            [FromForm] KybExtractRequest request, CancellationToken cancellationToken)
        {
            var response = await _verificationManager.ExtractFromUploadAsync(request, cancellationToken);
            return StatusCode(response.StatusCode, response);
        }

        // ── Back-office (admin) ────────────────────────────────────────────────────────────────

        // Review queue: list verification cases, optionally filtered (?status=UnderReview).
        [HttpGet("cases")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> ListCases([FromQuery] string? status)
            => Ok(await _verificationManager.ListCasesAsync(status));

        // Fetch the AI result attached to a specific verification case.
        [HttpGet("cases/{caseId:int}/ai-result")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> GetAiResult(int caseId)
        {
            var response = await _verificationManager.GetResultByCaseAsync(caseId);
            return StatusCode(response.StatusCode, response);
        }

        // List the held (pending) KYB documents of the case's factory, so the admin can review them.
        [HttpGet("cases/{caseId:int}/documents")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> GetPendingDocuments(int caseId)
        {
            var response = await _verificationManager.GetPendingDocumentsAsync(caseId);
            return StatusCode(response.StatusCode, response);
        }

        // Stream a held document's bytes (image/PDF) for viewing in the admin UI.
        [HttpGet("documents/{documentId:int}/content")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> GetPendingDocumentContent(int documentId)
        {
            var response = await _verificationManager.GetPendingDocumentContentAsync(documentId);
            if (!response.IsSuccess || response.Data is null)
                return StatusCode(response.StatusCode, response);

            return File(response.Data.Data, response.Data.ContentType, response.Data.FileName);
        }

        // Re-run an AI KYB analysis over a factory's permanently stored documents.
        [HttpPost("factories/{factoryId:int}/ai-run")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> RunAiVerification(int factoryId)
        {
            var response = await _verificationManager.RunAiVerificationAsync(factoryId);
            return StatusCode(response.StatusCode, response);
        }

        // Human officer's final decision. Approval completes the registration (documents move to
        // permanent storage); rejection discards the held documents. The AI recommendation is only
        // advisory — this is the binding step.
        [HttpPost("cases/{caseId:int}/decision")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DecideCase(int caseId, [FromBody] OfficerDecisionRequest request)
        {
            var reviewerId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid)
                ? uid
                : request.ReviewerId ?? 0;

            if (reviewerId <= 0)
                return BadRequest(BaseResponse.Failure("A reviewer (officer) id is required.", statusCode: 400));

            var response = await _verificationManager.DecideCaseAsync(
                caseId, reviewerId, request.Decision, request.Notes);
            return StatusCode(response.StatusCode, response);
        }
    }
}
