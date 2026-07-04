using System.Collections.Generic;

namespace DTOs.Admin
{
    // 1. الكروت الميمونة اللي بتظهر في القائمة اليمين
    public class DisputeSummaryDto
    {
        public int DisputeId { get; set; }
        public string DisputeIdentifier { get; set; } = null!; // DIS-102
        public string OrderIdentifier { get; set; } = null!; // ORD-1048
        public string BuyerName { get; set; } = null!;
        public string SellerName { get; set; } = null!;
        public string Reason { get; set; } = null!;
        public string Status { get; set; } = null!;
        public string StatusArabic { get; set; } = null!; // عشان نظهر "قيد المعاينة" أو "منتهية"

        // --- حقول جديدة لتاب النزاعات المنتهية ---
        public string? ResolutionDecision { get; set; } // تمت التسوية المالية
        public string? ResolutionDate { get; set; } // 2026-05-28
        public string? MediatorName { get; set; } // أحمد ممدوح (مشرف)
    }

    // 2. تفاصيل النزاع الكاملة مع الشات اللي بتفتح على الشمال
    public class DisputeDetailsDto
    {
        public int DisputeId { get; set; }
        public string DisputeIdentifier { get; set; } = null!;
        public string OrderIdentifier { get; set; } = null!;
        public string BuyerName { get; set; } = null!;
        public string SellerName { get; set; } = null!;
        public string Description { get; set; } = null!; // تفاصيل الشكوى الأساسية
        public string Status { get; set; } = null!;
        public List<DisputeMessageDto> ChatMessages { get; set; } = new();
    }

    // 3. رسائل الشات
    public class DisputeMessageDto
    {
        public string SenderName { get; set; } = null!;
        public string SenderRole { get; set; } = null!; // Buyer, Seller, Admin
        public string MessageText { get; set; } = null!;
        public string Time { get; set; } = null!;
    }

    // 4. الطلب اللي هيبعته الفرونت إند لما الأدمن يقرر يقفل النزاع
    public class ResolveDisputeRequest
    {
        public string ResolutionAction { get; set; } = null!; // "RefundBuyer" أو "PayoutSeller"
        public string Notes { get; set; } = null!; // ملاحظات القرار النهائي
    }

    // كلاس جديد عشان استقبال رسالة الأدمن
    public class AdminMessageRequest
    {
        public string MessageText { get; set; } = null!;
    }



}