using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Repositories.Notifications
{
    public interface IEmailOutboxRepository
    {
        // Lấy tối đa batchSize email Pending đã đến hạn (NextAttemptAt ≤ now) và "thuê" chúng trong lease bằng cách đẩy NextAttemptAt ra xa,
        // để hai lượt chạy chồng nhau không gửi trùng một email (SRS giả định A7). Lượt chạy lỗi giữa chừng thì email tự đến hạn lại sau lease
        Task<List<EmailOutbox>> ClaimDueAsync(DateTime nowUtc, TimeSpan lease, int batchSize);

        // Xếp một email vào hàng đợi để EmailOutboxWorker gửi
        Task AddAsync(EmailOutbox email);

        // Ghi kết quả một lần gửi: trạng thái, số lần thử, lần thử kế tiếp và lỗi cuối
        Task UpdateAfterAttemptAsync(int id, EmailOutboxStatus status, int attempts, DateTime nextAttemptAt, string? lastError);
    }
}
