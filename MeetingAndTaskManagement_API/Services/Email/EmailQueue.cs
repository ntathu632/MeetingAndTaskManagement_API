using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Notifications;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Services.Email
{
    public class EmailQueue : IEmailQueue
    {
        private readonly IEmailOutboxRepository _repository;
        private readonly TimeProvider _timeProvider;

        public EmailQueue(IEmailOutboxRepository repository, TimeProvider timeProvider)
        {
            _repository = repository;
            _timeProvider = timeProvider;
        }

        public Task EnqueueAsync(string toEmail, string subject, string htmlBody)
        {
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            return _repository.AddAsync(new EmailOutbox
            {
                ToEmail = toEmail,
                Subject = subject,
                HtmlBody = htmlBody,
                Status = EmailOutboxStatus.Pending,
                NextAttemptAt = now,
                CreatedAt = now
            });
        }
    }
}
