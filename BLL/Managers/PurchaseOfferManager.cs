using BLL.DTOs.Common;
using BLL.DTOs.Offers;
using DAL.Models;
using DAL.Models.Enums;
using DAL.UnitOfWork;
using Microsoft.EntityFrameworkCore;

namespace BLL.Managers
{
    /// <summary>
    /// عروض الشراء المبدئية (Preliminary Offers):
    /// المشتري يرسل عرضاً → المورد يستلم إشعاراً ويقبل أو يرفض →
    /// عند القبول تُفتح محادثة تفاوض تلقائياً بين الطرفين (بدون إنشاء طلب) →
    /// المشتري ينشئ العقد لاحقاً من داخل المحادثة عبر generate-contract.
    /// </summary>
    public class PurchaseOfferManager : IPurchaseOfferManager
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly INotificationService _notificationService;

        public PurchaseOfferManager(IUnitOfWork unitOfWork, INotificationService notificationService)
        {
            _unitOfWork = unitOfWork;
            _notificationService = notificationService;
        }

        public async Task<BaseResponse<bool>> CreateOfferAsync(int buyerId, CreatePurchaseOfferDto dto)
        {
            var listing = await _unitOfWork.Repository<Listing>().GetByIdAsync(dto.ListingId);
            if (listing == null || listing.IsDeleted)
                return new BaseResponse<bool> { IsSuccess = false, Message = "عفواً، هذا الإعلان غير متاح." };

            if (dto.RequestedQuantity > listing.Quantity)
                return new BaseResponse<bool> { IsSuccess = false, Message = $"عفواً، الكمية المتاحة ({listing.Quantity} طن) أقل من المطلوبة." };

            var factory = await _unitOfWork.Repository<Factory>().GetByIdAsync(listing.FactoryId);
            if (factory == null) return new BaseResponse<bool> { IsSuccess = false, Message = "بيانات المصنع غير مكتملة." };
            if (factory.UserId == buyerId) return new BaseResponse<bool> { IsSuccess = false, Message = "لا يمكنك الشراء لنفسك." };

            // منع تكرار العروض المعلقة على نفس الخامة من نفس المشتري
            var hasPendingOffer = await _unitOfWork.Repository<PurchaseOffer>().Query()
                .AnyAsync(o => o.ListingId == dto.ListingId
                            && o.BuyerId == buyerId
                            && o.Status == OfferStatus.Pending
                            && !o.IsDeleted);

            if (hasPendingOffer)
                return new BaseResponse<bool> { IsSuccess = false, Message = "لديك عرض معلق بالفعل على هذه الخامة. انتظر رد المورد أو اسحب عرضك السابق." };

            var offer = new PurchaseOffer
            {
                ListingId = dto.ListingId,
                BuyerId = buyerId,
                RequestedQuantity = dto.RequestedQuantity,
                OfferedPricePerTon = dto.OfferedPricePerTon,
                TotalValue = dto.RequestedQuantity * dto.OfferedPricePerTon,
                BuyerMessage = dto.BuyerMessage,
                Status = OfferStatus.Pending,
                CreatedAt = DateTime.UtcNow
            };

            await _unitOfWork.Repository<PurchaseOffer>().AddAsync(offer);
            await _unitOfWork.SaveChangesAsync();

            // إشعار المورد (داخل التطبيق + SignalR + بريد إلكتروني)
            await _notificationService.SendNotificationAsync(
                factory.UserId,
                "عرض شراء مبدئي جديد",
                $"تلقيت عرض شراء مبدئي على {listing.Title}: {dto.RequestedQuantity} طن بسعر {dto.OfferedPricePerTon} ج.م/طن. راجع العرض واقبله لبدء التفاوض أو ارفضه.",
                "offer_received",
                "/offers/received");

            return new BaseResponse<bool> { IsSuccess = true, Data = true, Message = "تم إرسال العرض بنجاح." };
        }

        public async Task<BaseResponse<RespondToPurchaseOfferResponseDto>> RespondToOfferAsync(int offerId, int sellerId, bool isAccepted)
        {
            int? chatId = null;
            string listingTitle;
            int buyerId;

            using (var transaction = await _unitOfWork.BeginTransactionAsync())
            {
                try
                {
                    var offer = await _unitOfWork.Repository<PurchaseOffer>().GetByIdAsync(offerId);
                    if (offer == null || offer.IsDeleted)
                        return BaseResponse<RespondToPurchaseOfferResponseDto>.Failure("العرض غير موجود.");

                    var listing = await _unitOfWork.Repository<Listing>().Query()
                        .Include(l => l.Factory)
                        .FirstOrDefaultAsync(l => l.Id == offer.ListingId);

                    if (listing == null || listing.Factory == null)
                        return BaseResponse<RespondToPurchaseOfferResponseDto>.Failure("بيانات الإعلان أو المصنع غير موجودة.");

                    if (listing.Factory.UserId != sellerId)
                        return BaseResponse<RespondToPurchaseOfferResponseDto>.Failure("غير مصرح لك بالرد.");

                    if (offer.Status != OfferStatus.Pending)
                        return BaseResponse<RespondToPurchaseOfferResponseDto>.Failure("تم الرد على هذا العرض مسبقاً.");

                    listingTitle = listing.Title;
                    buyerId = offer.BuyerId;
                    offer.Status = isAccepted ? OfferStatus.Accepted : OfferStatus.Rejected;

                    if (isAccepted)
                    {
                        // القبول يفتح محادثة تفاوض فقط — الطلب (Order) يُنشأ لاحقاً
                        // من داخل المحادثة عندما يضغط المشتري "إنشاء عقد".
                        var chat = await _unitOfWork.Repository<Chat>().Query()
                            .FirstOrDefaultAsync(c => c.ListingId == offer.ListingId && c.BuyerId == offer.BuyerId);

                        if (chat == null)
                        {
                            chat = new Chat
                            {
                                ListingId = offer.ListingId,
                                BuyerId = offer.BuyerId,
                                SellerId = sellerId,
                                Status = ChatStatus.Open,
                                StartedAt = DateTime.UtcNow,
                                Messages = new List<Message>
                                {
                                    new Message
                                    {
                                        SenderId = sellerId,
                                        Content = $"قبلت عرضك المبدئي على {listing.Title} ({offer.RequestedQuantity} طن بسعر {offer.OfferedPricePerTon} ج.م/طن). لنبدأ التفاوض على تفاصيل الصفقة.",
                                        MessageType = MessageType.Text,
                                        SentAt = DateTime.UtcNow
                                    }
                                }
                            };
                            await _unitOfWork.Repository<Chat>().AddAsync(chat);
                        }
                        else
                        {
                            // إعادة فتح المحادثة إن كانت مغلقة واستكمال التفاوض في نفس السلسلة
                            chat.Status = ChatStatus.Open;
                            await _unitOfWork.Repository<Message>().AddAsync(new Message
                            {
                                ChatId = chat.Id,
                                SenderId = sellerId,
                                Content = $"قبلت عرضك المبدئي على {listing.Title} ({offer.RequestedQuantity} طن بسعر {offer.OfferedPricePerTon} ج.م/طن). لنبدأ التفاوض على تفاصيل الصفقة.",
                                MessageType = MessageType.Text,
                                SentAt = DateTime.UtcNow
                            });
                        }

                        await _unitOfWork.SaveChangesAsync();
                        chatId = chat.Id;
                    }
                    else
                    {
                        await _unitOfWork.SaveChangesAsync();
                    }

                    await transaction.CommitAsync();
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            }

            // الإشعارات بعد نجاح الحفظ حتى لا تصل إشعارات عن عمليات لم تكتمل
            if (isAccepted)
            {
                await _notificationService.SendNotificationAsync(
                    buyerId,
                    "تم قبول عرضك المبدئي",
                    $"قبل المورد عرضك المبدئي على {listingTitle}. تم فتح محادثة تفاوض بينكما — يمكنك الآن التفاوض وإنشاء العقد من داخل المحادثة.",
                    "offer_accepted",
                    $"/chat/{chatId}");
            }
            else
            {
                await _notificationService.SendNotificationAsync(
                    buyerId,
                    "تم رفض عرضك المبدئي",
                    $"عذراً، رفض المورد عرضك المبدئي على {listingTitle}. يمكنك تقديم عرض جديد بسعر مختلف أو تصفح خامات أخرى.",
                    "offer_rejected",
                    "/offers/sent");
            }

            var result = new RespondToPurchaseOfferResponseDto
            {
                OfferId = offerId,
                IsAccepted = isAccepted,
                ChatId = chatId
            };

            var message = isAccepted
                ? "تم قبول العرض وفتح محادثة التفاوض مع المشتري."
                : "تم رفض العرض وإخطار المشتري.";

            return BaseResponse<RespondToPurchaseOfferResponseDto>.Success(result, message);
        }

        public async Task<BaseResponse<bool>> WithdrawOfferAsync(int offerId, int buyerId)
        {
            var offer = await _unitOfWork.Repository<PurchaseOffer>().Query()
                .Include(o => o.Listing)
                .ThenInclude(l => l.Factory)
                .FirstOrDefaultAsync(o => o.Id == offerId);

            if (offer == null || offer.IsDeleted)
                return BaseResponse<bool>.Failure("العرض غير موجود.");

            if (offer.BuyerId != buyerId)
                return BaseResponse<bool>.Failure("غير مصرح لك بسحب هذا العرض.");

            if (offer.Status != OfferStatus.Pending)
                return BaseResponse<bool>.Failure("يمكن سحب العروض المعلقة فقط.");

            offer.Status = OfferStatus.Withdrawn;
            _unitOfWork.Repository<PurchaseOffer>().Update(offer);
            await _unitOfWork.SaveChangesAsync();

            var sellerUserId = offer.Listing?.Factory?.UserId;
            if (sellerUserId.HasValue)
            {
                await _notificationService.SendNotificationAsync(
                    sellerUserId.Value,
                    "تم سحب عرض شراء",
                    $"قام المشتري بسحب عرضه المبدئي على {offer.Listing!.Title}.",
                    "offer_updated",
                    "/offers/received");
            }

            return BaseResponse<bool>.Success(true, "تم سحب العرض بنجاح.");
        }

        public async Task<BaseResponse<List<PurchaseOfferDto>>> GetBuyerOffersAsync(int buyerId)
        {
            var chats = _unitOfWork.Repository<Chat>().Query();

            var rows = await _unitOfWork.Repository<PurchaseOffer>().Query()
                .AsNoTracking()
                .Where(o => o.BuyerId == buyerId && !o.IsDeleted)
                .OrderByDescending(o => o.CreatedAt)
                .Select(o => new
                {
                    Offer = o,
                    ListingTitle = o.Listing.Title,
                    // الطرف الآخر بالنسبة للمشتري هو المورد صاحب الإعلان
                    CounterpartyUserId = o.Listing.Factory.UserId,
                    ChatId = chats
                        .Where(c => c.ListingId == o.ListingId && c.BuyerId == o.BuyerId)
                        .Select(c => (int?)c.Id)
                        .FirstOrDefault()
                })
                .ToListAsync();

            var offers = rows.Select(r => ToDto(r.Offer, r.ListingTitle, r.CounterpartyUserId, r.ChatId)).ToList();
            return new BaseResponse<List<PurchaseOfferDto>> { IsSuccess = true, Data = offers, Message = "تم جلب العروض المرسلة." };
        }

        public async Task<BaseResponse<List<PurchaseOfferDto>>> GetSellerOffersAsync(int sellerId)
        {
            var chats = _unitOfWork.Repository<Chat>().Query();

            var rows = await _unitOfWork.Repository<PurchaseOffer>().Query()
                .AsNoTracking()
                .Where(o => o.Listing.Factory.UserId == sellerId && !o.IsDeleted)
                .OrderByDescending(o => o.CreatedAt)
                .Select(o => new
                {
                    Offer = o,
                    ListingTitle = o.Listing.Title,
                    // الطرف الآخر بالنسبة للمورد هو المشتري
                    CounterpartyUserId = o.BuyerId,
                    ChatId = chats
                        .Where(c => c.ListingId == o.ListingId && c.BuyerId == o.BuyerId)
                        .Select(c => (int?)c.Id)
                        .FirstOrDefault()
                })
                .ToListAsync();

            var offers = rows.Select(r => ToDto(r.Offer, r.ListingTitle, r.CounterpartyUserId, r.ChatId)).ToList();
            return new BaseResponse<List<PurchaseOfferDto>> { IsSuccess = true, Data = offers, Message = "تم جلب العروض المستلمة." };
        }

        private static PurchaseOfferDto ToDto(PurchaseOffer offer, string listingTitle, int counterpartyUserId, int? chatId)
        {
            return new PurchaseOfferDto
            {
                Id = offer.Id,
                ListingId = offer.ListingId,
                ListingTitle = listingTitle,
                BuyerId = offer.BuyerId,
                RequestedQuantity = offer.RequestedQuantity,
                OfferedPricePerTon = offer.OfferedPricePerTon,
                TotalValue = offer.TotalValue,
                BuyerMessage = offer.BuyerMessage,
                Status = offer.Status.ToString(),
                CreatedAt = offer.CreatedAt,
                CounterpartyCode = $"FYD-{counterpartyUserId + 2000}",
                ChatId = chatId
            };
        }
    }
}
