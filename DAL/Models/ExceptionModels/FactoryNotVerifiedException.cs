using System.Net;

namespace DAL.Models.ExceptionModels
{
    /// <summary>
    /// Thrown when a factory that has not passed admin KYB approval tries to trade
    /// (create listings / place orders). Pending factories can log in but not sell or buy.
    /// </summary>
    public class FactoryNotVerifiedException : BaseBusinessException
    {
        public FactoryNotVerifiedException()
            : base("لا يمكنك البيع أو الشراء قبل اعتماد حسابك من الإدارة. حالة حسابك الحالية: قيد المراجعة.",
                   HttpStatusCode.Forbidden)
        {
        }
    }
}
