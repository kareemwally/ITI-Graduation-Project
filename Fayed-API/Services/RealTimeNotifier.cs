using BLL.Notifications;
using Fayed_API.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace Fayed_API.Services
{
    public class RealTimeNotifier : IRealTimeNotifier
    {
        private readonly IHubContext<NotificationHub> _notificationHub;
        private readonly IHubContext<ChatHub> _chatHub;

        public RealTimeNotifier(
            IHubContext<NotificationHub> notificationHub,
            IHubContext<ChatHub> chatHub)
        {
            _notificationHub = notificationHub;
            _chatHub = chatHub;
        }

        public async Task SendToUserAsync(int userId, object notification)
        {
            await _notificationHub.Clients
                .Group($"notifications_{userId}")
                .SendAsync("ReceiveNotification", notification);
        }

        public async Task SendMessageToChatAsync(int chatId, object message)
        {
            // "NewMessage" is the event name documented in docs/api-integration-guide.md §17.2.
            await _chatHub.Clients
                .Group($"chat_{chatId}")
                .SendAsync("NewMessage", message);
        }

        public async Task NotifyChatListChangedAsync(int userId, object payload)
        {
            await _chatHub.Clients
                .Group($"user_{userId}")
                .SendAsync("ChatListUpdated", payload);
        }
    }
}
