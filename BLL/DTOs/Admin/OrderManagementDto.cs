namespace DTOs.Admin
{
    public class OrderManagementDto
    {
        public int OrderId { get; set; }
        public string OrderIdentifier { get; set; } = null!; // ORD-1045
        public string BuyerCompanyName { get; set; } = null!; // الشركة المشترية
        public string SellerCompanyName { get; set; } = null!; // المصنع البائع
        public decimal ContractValue { get; set; } // قيمة العقد 
        public string ContractDate { get; set; } = null!; // تاريخ التعاقد

        // الحالتين اللي هيترسم بيهم الـ Badges في الـ UI
        public string DeliveryStatus { get; set; } = null!;
        public string EscrowStatus { get; set; } = null!;
    }
}