using BLL.DTOs.Documents;
using BLL.Managers.Documents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Fayed_API.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class DocumentsController : ControllerBase
    {
        private readonly IDocumentManager _documentManager;

        public DocumentsController(IDocumentManager documentManager)
        {
            _documentManager = documentManager;
        }

        // Upload a single KYB document for a factory (multipart/form-data: file + documentType).
        // Documents are stored first; verification reads them afterwards.
        // Only the factory's owner (or an admin) may upload.
        [HttpPost("factories/{factoryId:int}")]
        [RequestSizeLimit(20_000_000)] // 20 MB
        public async Task<IActionResult> UploadFactoryDocument(
            int factoryId, [FromForm] UploadFactoryDocumentRequest request)
        {
            if (!TryGetCurrentUserId(out var userId)) return Unauthorized();

            var response = await _documentManager.UploadFactoryDocumentAsync(
                factoryId, request.File, request.DocumentType, userId, User.IsInRole("Admin"));
            return StatusCode(response.StatusCode, response);
        }

        // List the documents already uploaded for a factory (owner or admin only).
        [HttpGet("factories/{factoryId:int}")]
        public async Task<IActionResult> GetFactoryDocuments(int factoryId)
        {
            if (!TryGetCurrentUserId(out var userId)) return Unauthorized();

            var response = await _documentManager.GetFactoryDocumentsAsync(
                factoryId, userId, User.IsInRole("Admin"));
            return StatusCode(response.StatusCode, response);
        }

        private bool TryGetCurrentUserId(out int userId)
            => int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out userId);
    }
}
