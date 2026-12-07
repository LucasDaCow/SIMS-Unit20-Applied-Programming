namespace SIMS.Application.Interfaces
{
    public interface INotificationService
    {
        Task<bool> SendAsync(string recipient, string message);
    }
}