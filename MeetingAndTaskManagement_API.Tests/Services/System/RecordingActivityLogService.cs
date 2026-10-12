using MeetingAndTaskManagement_API.Services.System;
using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.System;

namespace MeetingAndTaskManagement_API.Tests.Services.System
{
    // Ghi nhớ các mục nhật ký mà Service được kiểm thử đã gửi đi
    public class RecordingActivityLogService : IActivityLogService
    {
        public record Entry(string Action, int? UserId, string? EntityType, int? EntityId, string? Detail, bool IsAdminOverride);

        public List<Entry> Entries { get; } = new();

        public Task LogAsync(string action, int? userId, string? entityType = null, int? entityId = null, string? detail = null, bool isAdminOverride = false)
        {
            Entries.Add(new Entry(action, userId, entityType, entityId, detail, isAdminOverride));
            return Task.CompletedTask;
        }

        // Người thực hiện lấy từ phiên đăng nhập; trong test không có phiên nên ghi nhận UserId = null
        public Task LogCurrentUserAsync(string action, string? entityType = null, int? entityId = null, string? detail = null, bool isAdminOverride = false)
        {
            return LogAsync(action, null, entityType, entityId, detail, isAdminOverride);
        }

        public Task<PagedResultDTO<ActivityLogDTO>> GetListAsync(ActivityLogQueryDTO query)
        {
            throw new NotSupportedException();
        }

        public Task<List<ActivityLogDailyDTO>> GetDailyAsync(int days)
        {
            throw new NotSupportedException();
        }

        public Task<PagedResultDTO<ActivityLogUserSummaryDTO>> GetUserSummariesAsync(int page, int pageSize)
        {
            throw new NotSupportedException();
        }
    }
}
