namespace DTOs.Admin
{
    // 1. DTO شاشة رقابة الإعلانات
    public class PendingListingDto
    {
        public int ListingId { get; set; }
        public string ListingIdentifier { get; set; } = null!; // LST-502
        public string Title { get; set; } = null!;
        public string SellerName { get; set; } = null!;
        public string CategoryName { get; set; } = null!;
        public string QuantityText { get; set; } = null!; // 2 طن
        public string PriceText { get; set; } = null!; // 180,000 ج.م
    }

    // 2. DTO شاشة المستردات والأرباح (من جدول Transactions)
    public class FinancialTransactionDto
    {
        public int TransactionId { get; set; }
        public string TransactionIdentifier { get; set; } = null!; // TXN-9021
        public string BeneficiaryName { get; set; } = null!; // المستفيد
        public string TransactionType { get; set; } = null!; // أرباح بائع / استرداد مشتري
        public string AmountText { get; set; } = null!; // 24,000 ج.م
        public string PaymentGateway { get; set; } = null!; // بوابة الصرف
    }

    // 3. DTO شاشة سجل المعاملات (Ledger)
    public class OrderLedgerDto
    {
        public string TransactionIdentifier { get; set; } = null!; // PAY-7829-AB
        public string OrderIdentifier { get; set; } = null!; // ORD-1042
        public string TotalValueText { get; set; } = null!; // القيمة الإجمالية
        public string CommissionText { get; set; } = null!; // عمولة فايض مثلاً: 750 ج.م (5.0%)
        public string PaymentMethod { get; set; } = null!; // طريقة السداد
        public string DateTimeText { get; set; } = null!; // التاريخ والتوقيت
    }
    public class PaymentGatewaySettingsDto
    {
        public bool IsFawryEnabled { get; set; }
        public string FawryMerchantId { get; set; } = null!;
        public bool IsPaymobEnabled { get; set; }
        public string PaymobSecretKey { get; set; } = null!;
        public string BankName { get; set; } = null!;
        public string BankIban { get; set; } = null!;
    }


}