using BLL.DTOs.Admin;
using BLL.DTOs.Common;
using DTOs.Admin;

namespace BLL.Managers.AdminManager
{
    public interface IAdminManager
    {
        Task<BaseResponse<DashboardStatsDto>> GetDashboardStatsAsync();

        // verf
        Task<BaseResponse<IEnumerable<PendingKybDto>>> GetPendingKybRequestsAsync();
        // استرجاع التفاصيل
        Task<BaseResponse<KybDetailsDto>> GetKybDetailsAsync(int caseId);

        // اتخاذ القرار (بتاخد الـ caseId، الـ Request اللي جاي، والـ adminId عشان الـ AuditLog)
        Task<BaseResponse<bool>> SubmitKybDecisionAsync(int caseId, KybDecisionRequest request, int adminId);

        // جلب قائمة المستخدمين مع الفلترة والبحث
        Task<BaseResponse<IEnumerable<UserManagementDto>>> GetUsersManagementListAsync(string? searchTerm, bool onlySuspended);

        // عمل حظر أو تفعيل للحساب (Toggle)
        Task<BaseResponse<bool>> ToggleUserSuspensionAsync(int userId, int adminId);

        // جلب قائمة النزاعات بناءً على الحالة (Open, Resolved, etc.)
        Task<BaseResponse<IEnumerable<DisputeSummaryDto>>> GetDisputesListAsync(string status);

        // جلب تفاصيل نزاع معين مع الشات
        Task<BaseResponse<DisputeDetailsDto>> GetDisputeDetailsAsync(int disputeId);

        // حل النزاع وإصدار الحكم المالي
        Task<BaseResponse<bool>> ResolveDisputeAsync(int disputeId, ResolveDisputeRequest request, int adminId);

        // جلب قائمة الطلبات والمدفوعات 
        Task<BaseResponse<IEnumerable<OrderManagementDto>>> GetOrdersAndEscrowListAsync();
        // جلب سجل أحداث النظام (Audit Logs)
        Task<BaseResponse<IEnumerable<SystemLogDto>>> GetSystemLogsAsync();

        // إدارة الإعلانات
        Task<BaseResponse<IEnumerable<PendingListingDto>>> GetPendingListingsAsync();
        Task<BaseResponse<bool>> DecideOnListingAsync(int listingId, bool isApproved, int adminId);

        // الإدارة المالية (التابات الجديدة)
        Task<BaseResponse<IEnumerable<FinancialTransactionDto>>> GetRefundsAndProfitsAsync();
        Task<BaseResponse<IEnumerable<OrderLedgerDto>>> GetTransactionsLedgerAsync();
        Task<BaseResponse<bool>> ManualEscrowReleaseAsync(int orderId, int adminId);

        // إرسال رسالة من الأدمن في شات النزاع
        Task<BaseResponse<bool>> SendDisputeMessageAsync(int disputeId, string message, int adminId);
        // تحليلات المنصة وتقارير المبيعات
        Task<BaseResponse<PlatformAnalyticsDto>> GetPlatformAnalyticsAsync();
        Task<BaseResponse<IEnumerable<ReportItemDto>>> GetSalesReportsAsync();

        // إعدادات بوابات الدفع
        Task<BaseResponse<PaymentGatewaySettingsDto>> GetPaymentSettingsAsync();
        Task<BaseResponse<bool>> UpdatePaymentSettingsAsync(PaymentGatewaySettingsDto settings, int adminId);

        // إضافات سجل النظام
        Task<BaseResponse<bool>> ClearSystemLogsAsync(int adminId);
        Task<BaseResponse<byte[]>> ExportSystemLogsAsync(); // لتنزيل الملف
    }
}