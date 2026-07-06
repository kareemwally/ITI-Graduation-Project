using System.ComponentModel.DataAnnotations;

namespace BLL.DTOs.Contracts
{
    public class PaymentRequestDto
    {
        [Required(ErrorMessage = "Card holder name is required")]
        public string CardHolderName { get; set; } = null!;

        [Required(ErrorMessage = "Card number is required")]
        [RegularExpression(@"^\d{16}$", ErrorMessage = "Card number must be exactly 16 digits")]
        public string CardNumber { get; set; } = null!;

        [Required(ErrorMessage = "Expiry date is required")]
        [RegularExpression(@"^\d{2}/\d{2}$", ErrorMessage = "Expiry date must be in MM/yy format")]
        public string ExpiryDate { get; set; } = null!;

        [Required(ErrorMessage = "CVV is required")]
        [RegularExpression(@"^\d{3,4}$", ErrorMessage = "CVV must be 3 or 4 digits")]
        public string CVV { get; set; } = null!;

        [Range(0.01, double.MaxValue, ErrorMessage = "Amount must be greater than zero")]
        public decimal Amount { get; set; }
    }
}
