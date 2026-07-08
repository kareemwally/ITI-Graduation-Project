using System.Collections.Generic;

namespace DTOs.Admin
{
    // 1. تفاصيل المصنع والمستندات اللي هتعرضها في الـ UI
    public class KybDetailsDto
    {
        public int CaseId { get; set; }
        public string CaseStatus { get; set; } = null!;
        public string SubmittedAt { get; set; } = null!;

        // --- بيانات تسجيل صاحب الطلب (من قاعدة البيانات) ---
        public int ApplicantUserId { get; set; }
        public string ApplicantName { get; set; } = null!;
        public string? ApplicantEmail { get; set; }
        public string? ApplicantPhone { get; set; }
        public string? ApplicantNationalId { get; set; }
        public string ApplicantRegisteredAt { get; set; } = null!;
        public string ApplicantStatus { get; set; } = null!; // Pending / Verified / Rejected

        public string CompanyName { get; set; } = null!;
        public string CommercialRegistryNo { get; set; } = null!;
        public string TaxCardNo { get; set; } = null!;
        public string Address { get; set; } = null!;
        public string Sector { get; set; } = null!;
        public List<KybDocumentDto> Documents { get; set; } = new();

        public decimal? AiConfidenceScore { get; set; } // نسبة الموثوقية عشان تترسم 87%
        public string? AiRecommendation { get; set; } // توصية الـ AI (Approve/Review)
        public string? AiMismatches { get; set; } // عشان الفرونت يرسم علامات الـ (صح) أو التحذيرات بناءً على الـ JSON ده
    }

    // 2. المستندات المرفقة (نوع المستند ولينك الصورة)
    public class KybDocumentDto
    {
        public string DocumentType { get; set; } = null!;
        public string FileUrl { get; set; } = null!;
    }

    // 3. الطلب اللي هيتبعت من الفرونت إند لما الأدمن يوافق أو يرفض
    public class KybDecisionRequest
    {
        public bool IsApproved { get; set; }
        public string? RejectionReason { get; set; }
    }
}