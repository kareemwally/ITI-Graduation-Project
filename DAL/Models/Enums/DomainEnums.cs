namespace DAL.Models.Enums
{
    /// <summary>Verification state shared by Users and Factories (KYB).</summary>
    public enum VerificationStatus
    {
        Pending,
        Verified,
        Rejected
    }

    /// <summary>Lifecycle of a single factory verification case.</summary>
    public enum VerificationCaseStatus
    {
        Pending,
        UnderReview,
        Decided
    }

    /// <summary>Final human decision on a verification case.</summary>
    public enum VerificationDecision
    {
        Approved,
        Rejected
    }

    /// <summary>Recommendation produced by the AI verification model.</summary>
    public enum AIRecommendation
    {
        Approve,
        Review,
        Reject
    }

    /// <summary>
    /// Outcome of the government commercial-registry check (استعلام عن سجل تجاري) for a case.
    /// </summary>
    public enum GovCheckStatus
    {
        NotChecked,
        /// <summary>The registry exists on the government portal and matches the applicant.</summary>
        Confirmed,
        /// <summary>The portal returned no registry for the given numbers.</summary>
        NotFound,
        /// <summary>The registry exists but its data conflicts with the applicant's claims.</summary>
        Mismatch,
        /// <summary>The check could not be completed (portal error / expired session).</summary>
        Failed
    }

    /// <summary>Physical condition of the listed material.</summary>
    public enum MaterialCondition
    {
        New,
        Used,
        Scrap,
        ByProduct
    }

    /// <summary>Who handles delivery for a listing / order.</summary>
    public enum DeliveryType
    {
        SellerDelivery,
        BuyerPickup,
        Both
    }

    /// <summary>Preferred payment method on a listing.</summary>
    public enum PaymentMethod
    {
        BankTransfer,
        Cash,
        Both
    }

    /// <summary>Publication state of a listing.</summary>
    public enum ListingStatus
    {
        Draft,
        PendingApproval, // الإعلان في انتظار موافقة الأدمن (دي اللي هنجيبها في الشاشة)
        Published,       // الإعلان اتقبل وظهر
        Rejected,        // الإعلان اترفض
        Sold,
        Expired
    }

    /// <summary>Type of a listing media asset.</summary>
    public enum MediaType
    {
        Image,
        Video
    }

    /// <summary>State of a buyer/seller chat thread.</summary>
    public enum ChatStatus
    {
        Open,
        Closed,
        Archived
    }

    /// <summary>Kind of message inside a chat.</summary>
    public enum MessageType
    {
        Text,
        Offer,
        System
    }

    /// <summary>Lifecycle of a confirmed order.</summary>
    public enum OrderStatus
    {
        Pending = 1,         // عرض شراء معلق
        InProgress = 2,      // قيد التشغيل (بعد قبول العرض أو استلام الدفع)
        Completed = 3,        // مكتمل
        Cancelled = 4,        // ملغي
        ContractReview = 5,   // العقد قيد مراجعة المورد
        PaymentPending = 6,   // في انتظار دفع العربون من المشتري
        BuyerPaid = 7,        // المشتري دفع العربون والمبلغ في الضمان
        PayoutSent = 8        // تم تحرير المبلغ للبائع بعد التأكيد
    }

    /// <summary>Which party proposed a modification during negotiation.</summary>
    public enum PartyRole
    {
        Buyer,
        Seller
    }

    /// <summary>Type of a wallet ledger movement.</summary>
    public enum TransactionType
    {
        Deposit,
        Withdrawal,
        Freeze,
        Unfreeze,
        Commission,
        Refund
    }

    /// <summary>State of a wallet transaction.</summary>
    public enum TransactionStatus
    {
        Pending,
        Completed,
        Failed,
        Reversed
    }
    public enum DisputeStatus
    {
        Opened,
        UnderReview,
        Resolved,
        Cancelled
    }

    public enum DisputeReason
    {
        QualityIssue,
        Delay,
        NonPayment,
        WrongQuantity,
        Other
    }

    public enum OfferStatus
    {
        Pending,
        Accepted,
        Rejected,
        Withdrawn
    }
}
