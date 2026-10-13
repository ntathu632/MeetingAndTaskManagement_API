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
        int PageSize,
        string? Search = null,
        int? DepartmentId = null);

    // Tóm tắt hoạt động của một người dùng (không gồm người đã ẩn danh)
    public record UserActivitySummary(
        AppUser User,
        string? DepartmentName,
        int TotalActions,
        string? LastAction,
        DateTime? LastActionAt);

    // Số thao tác của một ngày theo giờ Việt Nam (Day là nửa đêm của ngày đó)
    public record ActivityDailyCount(DateTime Day, int Total, int Logins, int LoginsFailed);

    public interface IActivityLogRepository
    {
        // Chỉ trả những ngày có thao tác; From gồm, To không gồm (UTC)
        Task<List<ActivityDailyCount>> GetDailyCountsAsync(DateTime fromUtc, DateTime toUtc);

        // Mọi người dùng chưa ẩn danh, người hoạt động gần nhất trước, người chưa có hoạt động xếp cuối
        Task<(List<UserActivitySummary> Items, int TotalItems)> GetUserSummariesAsync(int page, int pageSize);

        // Kèm người thực hiện; mới nhất trước
        Task<(List<ActivityLog> Items, int TotalItems)> SearchAsync(ActivityLogSearchCriteria criteria);
        // Thêm nhật ký hoạt động, ghi xuống DB ở SaveChangesAsync
        void Add(ActivityLog log);
        Task SaveChangesAsync();
    }
}
