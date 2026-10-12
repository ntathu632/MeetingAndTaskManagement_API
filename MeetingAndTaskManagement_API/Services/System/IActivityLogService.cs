using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.System;

namespace MeetingAndTaskManagement_API.Services.System
{
    public interface IActivityLogService
    {
        // Các Service gọi sau khi thao tác đã lưu thành công. Lỗi khi ghi nhật ký chỉ được ghi log, không làm hỏng thao tác chính.
        // isAdminOverride: Admin ghi dữ liệu mà không giữ vai trò ngữ cảnh nào (BR-SYS-01)
        Task LogAsync(string action, int? userId, string? entityType = null, int? entityId = null, string? detail = null, bool isAdminOverride = false);

        // Như LogAsync nhưng lấy người thực hiện từ phiên đăng nhập hiện tại (token), dùng khi Service không nhận id người dùng
        Task LogCurrentUserAsync(string action, string? entityType = null, int? entityId = null, string? detail = null, bool isAdminOverride = false);

        // FR-SYS-01: chỉ Admin xem (kiểm ở Controller)
        Task<PagedResultDTO<ActivityLogDTO>> GetListAsync(ActivityLogQueryDTO query);

        // Tóm tắt hoạt động theo từng người dùng (mỗi người một dòng); chỉ Admin xem (kiểm ở Controller)
        Task<PagedResultDTO<ActivityLogUserSummaryDTO>> GetUserSummariesAsync(int page, int pageSize);

        // Số thao tác từng ngày trong N ngày gần nhất (gồm hôm nay, giờ Việt Nam), đủ N ngày kể cả ngày không có thao tác
        Task<List<ActivityLogDailyDTO>> GetDailyAsync(int days);
    }
}
