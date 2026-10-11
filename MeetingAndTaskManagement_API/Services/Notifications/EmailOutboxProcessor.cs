using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Notifications;
using MeetingAndTaskManagement_API.Services.Email;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Services.Notifications
{
    public class EmailOutboxProcessor : IEmailOutboxProcessor
    {
        // BR-NTF-04
        public const int MaxAttempts = 3;
        public static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(5);

        private const int BatchSize = 50;
        // Thời gian "thuê" email khi đang gửi, đủ dài hơn thời gian chờ SMTP
        private static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);
        // Tên miền dành riêng, không có thư thật: gửi ra ngoài chỉ sinh thư báo lỗi trả về
        private static readonly string[] UnroutableSuffixes = { ".local", ".invalid", ".example", ".test" };

        private readonly IEmailOutboxRepository _repository;
        private readonly IEmailService _emailService;
        private readonly ILogger<EmailOutboxProcessor> _logger;

        public EmailOutboxProcessor(IEmailOutboxRepository repository, IEmailService emailService, ILogger<EmailOutboxProcessor> logger)
        {
            _repository = repository;
            _emailService = emailService;
            _logger = logger;
        }

        public async Task<int> ProcessAsync(DateTime nowUtc)
        {
            var emails = await _repository.ClaimDueAsync(nowUtc, Lease, BatchSize);
            foreach (var email in emails)
            {
                await ProcessOneAsync(email, nowUtc);
            }
            return emails.Count;
        }

        private async Task ProcessOneAsync(EmailOutbox email, DateTime nowUtc)
        {
            var attempts = email.Attempts + 1;

            if (IsUnroutable(email.ToEmail))
            {
                // Địa chỉ dùng cho dữ liệu demo / kiểm thử: không gửi, không thử lại
                _logger.LogWarning("Bỏ qua email {EmailId} vì địa chỉ nhận không gửi được ra ngoài", email.Id);
                await _repository.UpdateAfterAttemptAsync(email.Id, EmailOutboxStatus.Failed, attempts, nowUtc, "Địa chỉ nhận thuộc tên miền không gửi được ra ngoài");
                return;
            }

            if (!_emailService.IsConfigured)
            {
                // NFR-REL-04: chưa cấu hình SMTP thì ghi vào log (không ghi nội dung vì có thể chứa liên kết đặt lại mật khẩu) và coi như đã gửi
                _logger.LogInformation("Email {EmailId} tới {ToEmail}: \"{Subject}\" (chưa cấu hình SMTP nên chỉ ghi log)", email.Id, email.ToEmail, email.Subject);
                await _repository.UpdateAfterAttemptAsync(email.Id, EmailOutboxStatus.Sent, attempts, nowUtc, null);
                return;
            }

            if (await _emailService.TrySendAsync(email.ToEmail, email.Subject, email.HtmlBody))
            {
                await _repository.UpdateAfterAttemptAsync(email.Id, EmailOutboxStatus.Sent, attempts, nowUtc, null);
                return;
            }

            if (attempts >= MaxAttempts)
            {
                _logger.LogError("Email {EmailId} gửi thất bại sau {Attempts} lần, chuyển sang Failed", email.Id, attempts);
                await _repository.UpdateAfterAttemptAsync(email.Id, EmailOutboxStatus.Failed, attempts, nowUtc, "Gửi qua SMTP thất bại");
                return;
            }

            await _repository.UpdateAfterAttemptAsync(email.Id, EmailOutboxStatus.Pending, attempts, nowUtc.Add(RetryDelay), "Gửi qua SMTP thất bại, sẽ thử lại");
        }

        private static bool IsUnroutable(string address)
        {
            var at = address.LastIndexOf('@');
            var domain = at < 0 ? address : address[(at + 1)..];
            return UnroutableSuffixes.Any(suffix => domain.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
        }
    }
}
