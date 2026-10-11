using MeetingAndTaskManagement_API.Models.Domain;

namespace MeetingAndTaskManagement_API.Repositories.System
{
    // From gồm, To không gồm (thời điểm UTC; service đã đổi từ ngày giờ Việt Nam sang)
    public record ActivityLogSearchCriteria(
        int? UserId,
        string? Action,
        bool? AdminOverride,
        DateTime? From,
        DateTime? To,
        int Page,
        int PageSize);

    public interface IActivityLogRepository
    {
        // Kèm người thực hiện; mới nhất trước
        Task<(List<ActivityLog> Items, int TotalItems)> SearchAsync(ActivityLogSearchCriteria criteria);
        void Add(ActivityLog log);
        Task SaveChangesAsync();
    }
}
