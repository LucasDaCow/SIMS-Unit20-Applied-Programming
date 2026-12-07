using SIMS.Application.Interfaces;
using System.Net;
using System.Net.Mail;

namespace SIMS.Infrastructure.Services
{
    public class SmtpEmailService : INotificationService
    {
        private readonly string _smtpHost;
        private readonly int _smtpPort;
        private readonly string _senderEmail;
        private readonly string _senderPassword;

        public SmtpEmailService(
            string smtpHost = "smtp.gmail.com",
            int smtpPort = 587,
            string senderEmail = "",
            string senderPassword = "")
        {
            _smtpHost = smtpHost;
            _smtpPort = smtpPort;
            _senderEmail = senderEmail;
            _senderPassword = senderPassword;
        }

        public async Task<bool> SendAsync(string recipient, string message)
        {
            if (string.IsNullOrWhiteSpace(recipient) ||
                string.IsNullOrWhiteSpace(_senderEmail) ||
                string.IsNullOrWhiteSpace(_senderPassword))
            {
                return false;
            }

            try
            {
                using var client = new SmtpClient(_smtpHost, _smtpPort)
                {
                    EnableSsl = true,
                    Credentials = new NetworkCredential(_senderEmail, _senderPassword)
                };

                using var mail = new MailMessage(_senderEmail, recipient, "[UniCore SIMS] System Notification", message);
                await client.SendMailAsync(mail);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}