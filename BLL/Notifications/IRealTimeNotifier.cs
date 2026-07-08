namespace BLL.Notifications
{
    public interface IRealTimeNotifier
    {
        Task SendToUserAsync(int userId, object notification);

        /// <summary>Broadcasts a new chat message to everyone joined to the chat's group.</summary>
        Task SendMessageToChatAsync(int chatId, object message);

        /// <summary>
        /// Tells a specific user their chat list changed (new message / unread count),
        /// even if they are not currently inside the chat room.
        /// </summary>
        Task NotifyChatListChangedAsync(int userId, object payload);
    }
}
