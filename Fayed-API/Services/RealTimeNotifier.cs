using BLL.Notifications;
using Fayed_API.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace Fayed_API.Services
{
    public class RealTimeNotifier : IRealTimeNotifier
    {
        private readonly IHubContext<NotificationHub> _hubContext;

        public RealTimeNotifier(IHubContext<NotificationHub> hubContext)
        {
            _hubContext = hubContext;
        }

        public async Task SendToUserAsync(int userId, object notification)
        {
            await _hubContext.Clients
                .Group($"notifications_{userId}")
                .SendAsync("ReceiveNotification", notification);
        }
    }
}
