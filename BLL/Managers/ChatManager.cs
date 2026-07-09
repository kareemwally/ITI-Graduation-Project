using BLL.DTOs.Chat;
using BLL.DTOs.Common;
using BLL.Mapping.Chat;
using BLL.Notifications;
using DAL.Models;
using DAL.Models.Enums;
using DAL.Models.ExceptionModels;
using DAL.UnitOfWork;
using Microsoft.EntityFrameworkCore;

namespace BLL.Managers
{
    public class ChatManager : IChatManager
    {
        private readonly IUnitOfWork _uow;
        private readonly IRealTimeNotifier? _realTimeNotifier;

        public ChatManager(IUnitOfWork uow, IRealTimeNotifier? realTimeNotifier = null)
        {
            _uow = uow;
            _realTimeNotifier = realTimeNotifier;
        }

        public async Task<BaseResponse<List<ChatDto>>> GetMyChatsAsync(int currentUserId)
        {
            var chats = await _uow.Repository<Chat>().Query()
                .AsNoTracking()
                .Include(c => c.Listing)
                .Include(c => c.Buyer)
                .Include(c => c.Seller)
                .Include(c => c.Messages)
                .Where(c => c.BuyerId == currentUserId || c.SellerId == currentUserId)
                .OrderByDescending(c => c.Messages.Any()
                    ? c.Messages.Max(m => m.SentAt)
                    : c.StartedAt)
                .ToListAsync();

            var dtos = chats.Select(c =>
            {
                var otherId = c.BuyerId == currentUserId ? c.SellerId : c.BuyerId;
                var otherCode = $"FYD-{otherId + 2000}";
                var lastMsg = c.Messages.MaxBy(m => m.SentAt)?.Content;
                var unread = c.Messages.Count(m => !m.IsRead && m.SenderId != currentUserId);
                return c.ToChatDto(currentUserId, otherCode, lastMsg, unread);
            }).ToList();

            return BaseResponse<List<ChatDto>>.Success(dtos, "تم جلب المحادثات.");
        }

        public async Task<BaseResponse<ChatDetailsDto>> GetChatDetailsAsync(int chatId, int currentUserId)
        {
            var chat = await _uow.Repository<Chat>().Query()
                .AsNoTracking()
                .Include(c => c.Listing)
                .Include(c => c.Buyer)
                .Include(c => c.Seller)
                .Include(c => c.Messages.OrderBy(m => m.SentAt))
                .ThenInclude(m => m.Sender)
                .FirstOrDefaultAsync(c => c.Id == chatId);

            if (chat == null)
                throw new ChatNotFoundException(chatId);

            if (chat.BuyerId != currentUserId && chat.SellerId != currentUserId)
                throw new OfferAccessDeniedException();

            var dto = new ChatDetailsDto
            {
                Id = chat.Id,
                ListingId = chat.ListingId,
                ListingTitle = chat.Listing?.Title ?? string.Empty,
                BuyerId = chat.BuyerId,
                BuyerName = chat.Buyer.Name,
                SellerId = chat.SellerId,
                SellerName = chat.Seller.Name,
                Status = chat.Status,
                StartedAt = chat.StartedAt,
                Messages = chat.Messages.Select(m => m.ToDto(m.Sender.Name)).ToList()
            };

            return BaseResponse<ChatDetailsDto>.Success(dto, "تم جلب المحادثة.");
        }

        public async Task<BaseResponse<ChatDetailsDto>> CreateChatAsync(int currentUserId, CreateChatDto dto)
        {
            var listing = await _uow.Repository<Listing>().Query()
                .Include(l => l.Factory)
                .FirstOrDefaultAsync(l => l.Id == dto.ListingId);

            if (listing == null)
                return BaseResponse<ChatDetailsDto>.Failure("الخامة غير موجودة.");

            if (listing.Factory == null)
                return BaseResponse<ChatDetailsDto>.Failure("المصنع صاحب الخامة غير موجود.");

            // إنشاء المحادثة idempotent: لو فيه محادثة قائمة لنفس (الخامة، المشتري) نرجعها بدلاً من الفشل
            var existingChat = await _uow.Repository<Chat>().Query()
                .FirstOrDefaultAsync(c => c.ListingId == dto.ListingId && c.BuyerId == currentUserId);

            if (existingChat != null)
                return await GetChatDetailsAsync(existingChat.Id, currentUserId);

            var chat = new Chat
            {
                ListingId = dto.ListingId,
                BuyerId = currentUserId,
                SellerId = listing.Factory.UserId,
                Status = ChatStatus.Open,
                StartedAt = DateTime.UtcNow
            };

            await _uow.Repository<Chat>().AddAsync(chat);
            await _uow.SaveChangesAsync();

            return await GetChatDetailsAsync(chat.Id, currentUserId);
        }

        public async Task<BaseResponse<MessageDto>> SendMessageAsync(int chatId, int currentUserId, SendMessageDto dto)
        {
            var chat = await _uow.Repository<Chat>().GetByIdAsync(chatId);

            if (chat == null)
                throw new ChatNotFoundException(chatId);

            if (chat.BuyerId != currentUserId && chat.SellerId != currentUserId)
                throw new OfferAccessDeniedException();

            if (chat.Status != ChatStatus.Open)
                return BaseResponse<MessageDto>.Failure("المحادثة مغلقة. لا يمكن إرسال رسائل جديدة.");

            var message = new Message
            {
                ChatId = chatId,
                SenderId = currentUserId,
                Content = dto.Content,
                MessageType = dto.MessageType,
                AttachmentUrl = dto.AttachmentUrl,
                SentAt = DateTime.UtcNow
            };

            await _uow.Repository<Message>().AddAsync(message);
            await _uow.SaveChangesAsync();

            var sender = await _uow.Repository<User>().GetByIdAsync(currentUserId);
            var dtoResult = message.ToDto(sender?.Name ?? "Unknown");

            // Real-time delivery (fire-and-forget — a SignalR failure must not fail the send)
            if (_realTimeNotifier != null)
            {
                try
                {
                    await _realTimeNotifier.SendMessageToChatAsync(chatId, dtoResult);

                    var recipientId = chat.BuyerId == currentUserId ? chat.SellerId : chat.BuyerId;
                    await _realTimeNotifier.NotifyChatListChangedAsync(
                        recipientId, new { chatId, lastMessage = dtoResult });
                }
                catch
                {
                    // The message is already persisted; the recipient will see it on next fetch.
                }
            }

            return BaseResponse<MessageDto>.Success(dtoResult, "تم إرسال الرسالة.");
        }

        public async Task<BaseResponse<bool>> MarkMessagesAsReadAsync(int chatId, int currentUserId)
        {
            var chat = await _uow.Repository<Chat>().Query()
                .Include(c => c.Messages)
                .FirstOrDefaultAsync(c => c.Id == chatId);

            if (chat == null)
                throw new ChatNotFoundException(chatId);

            if (chat.BuyerId != currentUserId && chat.SellerId != currentUserId)
                throw new OfferAccessDeniedException();

            foreach (var msg in chat.Messages.Where(m => !m.IsRead && m.SenderId != currentUserId))
            {
                msg.IsRead = true;
            }

            await _uow.SaveChangesAsync();
            return BaseResponse<bool>.Success(true, "تم تحديد جميع الرسائل كمقروءة.");
        }

        public async Task<BaseResponse<bool>> UpdateChatStatusAsync(int chatId, int currentUserId, ChatStatus status)
        {
            var chat = await _uow.Repository<Chat>().GetByIdAsync(chatId);

            if (chat == null)
                throw new ChatNotFoundException(chatId);

            if (chat.BuyerId != currentUserId && chat.SellerId != currentUserId)
                throw new OfferAccessDeniedException();

            chat.Status = status;
            _uow.Repository<Chat>().Update(chat);
            await _uow.SaveChangesAsync();

            return BaseResponse<bool>.Success(true, "تم تحديث حالة المحادثة.");
        }

        public async Task<BaseResponse<GenerateContractFromChatResponseDto>> GenerateContractFromChatAsync(int chatId, int currentUserId)
        {
            var chat = await _uow.Repository<Chat>().Query()
                .Include(c => c.Listing)
                .Include(c => c.Buyer)
                .Include(c => c.Seller)
                .FirstOrDefaultAsync(c => c.Id == chatId);

            if (chat == null)
                throw new ChatNotFoundException(chatId);

            if (chat.BuyerId != currentUserId)
                return BaseResponse<GenerateContractFromChatResponseDto>.Failure("Only the buyer can generate a contract from this chat.");

            if (chat.Status != ChatStatus.Open)
                return BaseResponse<GenerateContractFromChatResponseDto>.Failure("The chat is closed. Cannot generate a contract.");

            // Check if there's already an active order for this listing between these parties
            var existingOrder = await _uow.Repository<Order>().Query()
                .AnyAsync(o => o.ListingId == chat.ListingId
                            && o.BuyerId == chat.BuyerId
                            && o.SellerId == chat.SellerId
                            && o.Status != OrderStatus.Cancelled
                            && o.Status != OrderStatus.Completed);

            if (existingOrder)
                return BaseResponse<GenerateContractFromChatResponseDto>.Failure("يوجد طلب نشط بالفعل لهذه الخامة. استخدم الطلب الموجود.");

            // نملأ العقد مبدئياً من آخر عرض شراء مقبول بين الطرفين على نفس الخامة (إن وجد)،
            // وإلا نستخدم بيانات الإعلان كافتراضي — والمشتري يعدّلها في نموذج العقد.
            var acceptedOffer = await _uow.Repository<PurchaseOffer>().Query()
                .AsNoTracking()
                .Where(o => o.ListingId == chat.ListingId
                         && o.BuyerId == chat.BuyerId
                         && o.Status == OfferStatus.Accepted
                         && !o.IsDeleted)
                .OrderByDescending(o => o.CreatedAt)
                .FirstOrDefaultAsync();

            var defaultQuantity = acceptedOffer?.RequestedQuantity ?? chat.Listing.Quantity;
            var defaultPrice = acceptedOffer?.OfferedPricePerTon ?? chat.Listing.MinPrice;
            var totalPrice = defaultPrice * defaultQuantity;

            var order = new Order
            {
                ListingId = chat.ListingId,
                BuyerId = chat.BuyerId,
                SellerId = chat.SellerId,
                AgreedQuantity = defaultQuantity,
                AgreedPricePerUnit = defaultPrice,
                AgreedTotalPrice = totalPrice,
                Status = OrderStatus.InProgress,
                CreatedAt = DateTime.UtcNow
            };

            await _uow.Repository<Order>().AddAsync(order);
            await _uow.SaveChangesAsync();

            var dto = new GenerateContractFromChatResponseDto
            {
                OrderId = order.Id,
                ChatId = chatId,
                RedirectUrl = $"/orders/{order.Id}/contract/form"
            };

            return BaseResponse<GenerateContractFromChatResponseDto>.Success(dto, "تم إنشاء الطلب بنجاح. يمكنك الآن تعبئة نموذج العقد.");
        }
    }
}
