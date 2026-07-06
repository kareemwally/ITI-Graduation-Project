namespace BLL.DTOs.Contracts
{
    public class PaymentChargeResponseDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = null!;
        public string TransactionId { get; set; } = null!;
        public decimal AmountPaid { get; set; }
        public string? ContractPdfUrl { get; set; }
    }
}
