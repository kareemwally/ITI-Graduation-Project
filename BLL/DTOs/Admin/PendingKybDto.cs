namespace DTOs.Admin
{
    public class PendingKybDto
    {
        public int CaseId { get; set; } // الـ ID الحقيقي عشان نستخدمه في زرار المراجعة
        public string RequestNumber { get; set; } = null!; // رقم الطلب زي السكرينة (مثلاً REQ-789)
        public string CompanyName { get; set; } = null!; // اسم الشركة
        public string CommercialRegistryNo { get; set; } = null!; // السجل التجاري
        public string TaxCardNo { get; set; } = null!; // الرقم الضريبي
        public string SubmittedDate { get; set; } = null!; // تاريخ التقديم (متفرمت جاهز)
        public string ApplicantName { get; set; } = null!; // اسم صاحب الطلب
        public string? ApplicantEmail { get; set; } // إيميل صاحب الطلب
    }
}