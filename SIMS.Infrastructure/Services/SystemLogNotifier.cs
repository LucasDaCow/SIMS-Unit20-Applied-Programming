using SIMS.Application.Interfaces;
using SIMS.Infrastructure.Data;

namespace SIMS.Infrastructure.Services
{
    public class SystemLogNotifier : INotificationService
    {
        private readonly AppDbContext _dbContext;

        public SystemLogNotifier(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<bool> SendAsync(string recipient, string message)
        {
            if (string.IsNullOrWhiteSpace(recipient)) return false;

            _dbContext.SystemLogs.Add(new SystemLog
            {
                LogLevel = "Notification",
                Message = $"To: {recipient} | {message}",
                CreatedAt = DateTime.UtcNow
            });

            await _dbContext.SaveChangesAsync();
            return true;
        }
    }
}