using DAL.Models.Enums;

namespace BLL.Mapping.Orders
{
    public static class OrderStatusMapper
    {
        public static string ToArabicStatus(this OrderStatus status)
        {
            return status switch
            {
                OrderStatus.Pending => "معلق",
                OrderStatus.InProgress => "قيد التشغيل",
                OrderStatus.Completed => "مكتمل",
                OrderStatus.Cancelled => "ملغي",
                OrderStatus.ContractReview => "العقد قيد المراجعة",
                OrderStatus.PaymentPending => "بانتظار دفع العربون",
                OrderStatus.BuyerPaid => "قيد التجهيز",
                OrderStatus.PayoutSent => "تم تحويل المستحقات",
                _ => "قيد التشغيل"
            };
        }
    }
}
