using System.ComponentModel.DataAnnotations;

namespace BLL.DTOs.Offers
{
    public class CreatePurchaseOfferDto
    {
        [Required]
        [Range(1, int.MaxValue, ErrorMessage = "معرف الإعلان غير صالح.")]
        public int ListingId { get; set; }

        [Required]
        [Range(0.01, double.MaxValue, ErrorMessage = "الكمية المطلوبة يجب أن تكون أكبر من صفر.")]
        public decimal RequestedQuantity { get; set; }

        [Required]
        [Range(0.01, double.MaxValue, ErrorMessage = "سعر العرض يجب أن يكون أكبر من صفر.")]
        public decimal OfferedPricePerTon { get; set; }

        [MaxLength(1000)]
        public string? BuyerMessage { get; set; }
    }
}
