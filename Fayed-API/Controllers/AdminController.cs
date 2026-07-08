using BLL.DTOs.Admin;
using BLL.DTOs.Common;
using BLL.Managers.AdminManager;
using DTOs.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Fayed_API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin")]
    public class AdminController : ControllerBase
    {
        private readonly IAdminManager _adminManager;

        public AdminController(IAdminManager adminManager)
        {
            _adminManager = adminManager;
        }

        [HttpGet("dashboard")]
        public async Task<ActionResult<BaseResponse<DashboardStatsDto>>> GetDashboardOverview()
        {
            var response = await _adminManager.GetDashboardStatsAsync();
            return Ok(response);
        }

        /// <summary>
        /// يمسح كل بيانات الأعمال (مع الإبقاء على حساب الأدمن والفئات) ويعيد زرع قصة ديمو كاملة:
        /// مصانع موثقة، إعلانات، طلبات في كل مراحل الدورة، محافظ، شاتات، نزاعات وتقييمات.
        /// </summary>
        [HttpPost("seed-demo")]
        public async Task<ActionResult<BaseResponse<string>>> SeedDemoData(
            [FromServices] BLL.Seeding.IDemoDataSeeder seeder)
        {
            var summary = await seeder.ResetAsync();
            return Ok(BaseResponse<string>.Success(summary, "تم تجهيز بيانات الديمو بنجاح."));
        }

        [HttpGet("pending-kyb")]
        public async Task<ActionResult<BaseResponse<IEnumerable<PendingKybDto>>>> GetPendingKyb()
        {
            var response = await _adminManager.GetPendingKybRequestsAsync();
            return Ok(response);
        }

        [HttpGet("kyb-details/{caseId}")]
        public async Task<ActionResult<BaseResponse<KybDetailsDto>>> GetKybDetails(int caseId)
        {
            var response = await _adminManager.GetKybDetailsAsync(caseId);
            if (!response.IsSuccess) return NotFound(response);

            return Ok(response);
        }

        [HttpPost("kyb-decision/{caseId}")]
        public async Task<ActionResult<BaseResponse<bool>>> SubmitKybDecision(int caseId, [FromBody] KybDecisionRequest request)
        {
            // استخراج ID الأدمن من الـ Token
            var adminIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(adminIdClaim, out int adminId))
                return Unauthorized(BaseResponse<bool>.Failure("غير مصرح لك باتخاذ هذا القرار."));

            // لو رفض، لازم يكتب سبب
            if (!request.IsApproved && string.IsNullOrWhiteSpace(request.RejectionReason))
                return BadRequest(BaseResponse<bool>.Failure("يجب كتابة سبب الرفض."));

            var response = await _adminManager.SubmitKybDecisionAsync(caseId, request, adminId);

            if (!response.IsSuccess) return BadRequest(response);

            return Ok(response);
        }

        [HttpGet("users")]
        public async Task<ActionResult<BaseResponse<IEnumerable<UserManagementDto>>>> GetUsersManagement([FromQuery] string? search, [FromQuery] bool onlySuspended = false)
        {
            var response = await _adminManager.GetUsersManagementListAsync(search, onlySuspended);
            return Ok(response);
        }

        [HttpPost("toggle-suspension/{userId}")]
        public async Task<ActionResult<BaseResponse<bool>>> ToggleUserSuspension(int userId)
        {
            var adminIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(adminIdClaim, out int adminId))
                return Unauthorized(BaseResponse<bool>.Failure("غير مصرح لك باتخاذ هذا الإجراء."));

            var response = await _adminManager.ToggleUserSuspensionAsync(userId, adminId);
            if (!response.IsSuccess) return BadRequest(response);

            return Ok(response);
        }

        [HttpGet("disputes")]
        public async Task<ActionResult<BaseResponse<IEnumerable<DisputeSummaryDto>>>> GetDisputes([FromQuery] string status = "Open")
        {
            var response = await _adminManager.GetDisputesListAsync(status);
            return Ok(response);
        }

        [HttpGet("disputes/{disputeId}")]
        public async Task<ActionResult<BaseResponse<DisputeDetailsDto>>> GetDisputeDetails(int disputeId)
        {
            var response = await _adminManager.GetDisputeDetailsAsync(disputeId);
            if (!response.IsSuccess) return NotFound(response);
            return Ok(response);
        }

        [HttpPost("disputes/{disputeId}/resolve")]
        public async Task<ActionResult<BaseResponse<bool>>> ResolveDispute(int disputeId, [FromBody] ResolveDisputeRequest request)
        {
            var adminIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(adminIdClaim, out int adminId))
                return Unauthorized(BaseResponse<bool>.Failure("غير مصرح لك باتخاذ هذا القرار."));

            if (string.IsNullOrWhiteSpace(request.Notes))
                return BadRequest(BaseResponse<bool>.Failure("يجب كتابة ملاحظات القرار النهائي لتسجيلها قانونياً."));

            var response = await _adminManager.ResolveDisputeAsync(disputeId, request, adminId);
            if (!response.IsSuccess) return BadRequest(response);

            return Ok(response);
        }

        [HttpGet("orders-escrow")]
        public async Task<ActionResult<BaseResponse<IEnumerable<OrderManagementDto>>>> GetOrdersAndEscrow()
        {
            var response = await _adminManager.GetOrdersAndEscrowListAsync();
            return Ok(response);
        }

        [HttpGet("system-logs")]
        public async Task<ActionResult<BaseResponse<IEnumerable<SystemLogDto>>>> GetSystemLogs()
        {
            var response = await _adminManager.GetSystemLogsAsync();
            return Ok(response);
        }

        [HttpGet("pending-listings")]
        public async Task<ActionResult<BaseResponse<IEnumerable<PendingListingDto>>>> GetPendingListings()
        {
            var response = await _adminManager.GetPendingListingsAsync();
            return Ok(response);
        }

        [HttpPost("listings/{listingId}/decide")]
        public async Task<ActionResult<BaseResponse<bool>>> DecideOnListing(int listingId, [FromQuery] bool isApproved)
        {
            var adminIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(adminIdClaim, out int adminId))
                return Unauthorized(BaseResponse<bool>.Failure("غير مصرح."));

            var response = await _adminManager.DecideOnListingAsync(listingId, isApproved, adminId);
            if (!response.IsSuccess) return BadRequest(response);
            return Ok(response);
        }

        [HttpGet("finance/refunds-profits")]
        public async Task<ActionResult<BaseResponse<IEnumerable<FinancialTransactionDto>>>> GetRefundsAndProfits()
        {
            var response = await _adminManager.GetRefundsAndProfitsAsync();
            return Ok(response);
        }

        [HttpGet("finance/ledger")]
        public async Task<ActionResult<BaseResponse<IEnumerable<OrderLedgerDto>>>> GetTransactionsLedger()
        {
            var response = await _adminManager.GetTransactionsLedgerAsync();
            return Ok(response);
        }

        [HttpPost("finance/escrow/{orderId}/release")]
        public async Task<ActionResult<BaseResponse<bool>>> ManualEscrowRelease(int orderId)
        {
            var adminIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(adminIdClaim, out int adminId))
                return Unauthorized(BaseResponse<bool>.Failure("غير مصرح."));

            var response = await _adminManager.ManualEscrowReleaseAsync(orderId, adminId);
            if (!response.IsSuccess) return BadRequest(response);
            return Ok(response);
        }

        [HttpPost("disputes/{disputeId}/messages")]
        public async Task<ActionResult<BaseResponse<bool>>> SendDisputeMessage(int disputeId, [FromBody] AdminMessageRequest request)
        {
            var adminIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(adminIdClaim, out int adminId))
                return Unauthorized(BaseResponse<bool>.Failure("غير مصرح لك باتخاذ هذا القرار."));

            if (string.IsNullOrWhiteSpace(request.MessageText))
                return BadRequest(BaseResponse<bool>.Failure("لا يمكن إرسال رسالة فارغة."));

            var response = await _adminManager.SendDisputeMessageAsync(disputeId, request.MessageText, adminId);
            if (!response.IsSuccess) return BadRequest(response);

            return Ok(response);
        }

        [HttpGet("analytics/performance")]
        public async Task<ActionResult<BaseResponse<PlatformAnalyticsDto>>> GetPlatformAnalytics()
        {
            var response = await _adminManager.GetPlatformAnalyticsAsync();
            return Ok(response);
        }

        [HttpGet("analytics/sales-reports")]
        public async Task<ActionResult<BaseResponse<IEnumerable<ReportItemDto>>>> GetSalesReports()
        {
            var response = await _adminManager.GetSalesReportsAsync();
            return Ok(response);
        }

        [HttpDelete("system-logs/clear")]
        public async Task<ActionResult<BaseResponse<bool>>> ClearSystemLogs()
        {
            var adminIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(adminIdClaim, out int adminId)) return Unauthorized();
            return Ok(await _adminManager.ClearSystemLogsAsync(adminId));
        }

        [HttpGet("system-logs/download")]
        public async Task<IActionResult> DownloadSystemLogs()
        {
            var response = await _adminManager.ExportSystemLogsAsync();
            if (!response.IsSuccess) return BadRequest(response);
            return File(response.Data, "text/csv", $"SystemLogs_{DateTime.Now:yyyyMMdd}.csv");
        }

        [HttpGet("payment-settings")]
        public async Task<ActionResult<BaseResponse<PaymentGatewaySettingsDto>>> GetPaymentSettings()
        {
            var response = await _adminManager.GetPaymentSettingsAsync();
            return Ok(response);
        }

        [HttpPost("payment-settings")]
        public async Task<ActionResult<BaseResponse<bool>>> UpdatePaymentSettings([FromBody] PaymentGatewaySettingsDto settings)
        {
            var adminIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(adminIdClaim, out int adminId))
                return Unauthorized(BaseResponse<bool>.Failure("غير مصرح لك بتعديل الإعدادات."));

            var response = await _adminManager.UpdatePaymentSettingsAsync(settings, adminId);
            if (!response.IsSuccess) return BadRequest(response);
            return Ok(response);
        }


    }
}