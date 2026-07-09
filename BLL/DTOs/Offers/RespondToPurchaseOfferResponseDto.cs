namespace BLL.DTOs.Offers
{
    /// <summary>
    /// نتيجة رد المورد على عرض الشراء المبدئي.
    /// عند القبول يرجع معرف المحادثة التي فُتحت تلقائياً لبدء التفاوض.
    /// </summary>
    public class RespondToPurchaseOfferResponseDto
    {
        public int OfferId { get; set; }
        public bool IsAccepted { get; set; }

        /// <summary>معرف محادثة التفاوض (يُرجع فقط عند القبول).</summary>
        public int? ChatId { get; set; }
    }
}
