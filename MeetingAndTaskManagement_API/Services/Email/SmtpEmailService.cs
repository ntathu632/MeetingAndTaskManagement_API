using System.Net;
using System.Net.Mail;
using System.Text;
using MeetingAndTaskManagement_API.Options;
using Microsoft.Extensions.Options;

namespace MeetingAndTaskManagement_API.Services.Email
{
    public class SmtpEmailService : IEmailService
    {
        private const int TimeoutMilliseconds = 15000;

        private readonly SmtpOptions _options;
        private readonly ILogger<SmtpEmailService> _logger;

        public SmtpEmailService(IOptions<SmtpOptions> options, ILogger<SmtpEmailService> logger)
        {
            _options = options.Value;
            _logger = logger;
        }

        public bool IsConfigured => _options.IsConfigured;

        public async Task<bool> TrySendAsync(string toEmail, string subject, string htmlBody)
        {
            if (!_options.IsConfigured)
            {
                _logger.LogWarning("Chưa cấu hình SMTP (Smtp:Username, Smtp:AppPassword), bỏ qua việc gửi email");
                return false;
            }

            try
            {
                using var message = new MailMessage
                {
                    From = new MailAddress(_options.Username, _options.FromName, Encoding.UTF8),
                    Subject = subject,
                    SubjectEncoding = Encoding.UTF8,
                    Body = htmlBody,
                    BodyEncoding = Encoding.UTF8,
                    IsBodyHtml = true
                };
                message.To.Add(toEmail);

                using var client = new SmtpClient(_options.Host, _options.Port)
                {
                    EnableSsl = true,
                    Credentials = new NetworkCredential(_options.Username, _options.AppPassword),
                    Timeout = TimeoutMilliseconds
                };
                await client.SendMailAsync(message);
                return true;
            }
            catch (Exception exception)
            {
                // Chỉ ghi loại và thông điệp lỗi, không ghi nội dung email vì có thể chứa mật khẩu tạm
                _logger.LogError("Gửi email thất bại: {ExceptionType}: {Message}", exception.GetType().Name, exception.Message);
                return false;
            }
        }
    }
}
