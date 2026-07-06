namespace BLL.Notifications
{
    public interface IRealTimeNotifier
    {
        Task SendToUserAsync(int userId, object notification);
    }
}
