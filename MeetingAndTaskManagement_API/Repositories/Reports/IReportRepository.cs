using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Repositories.Reports
{
    // Một công việc thuộc báo cáo (BR-RPT-01)
    public record TaskReportRow(
        WorkTaskStatus Status,
        DateOnly? DueDate,
        DateTime? CompletedAt,
        int AssigneeId,
        string AssigneeName,
        int? DepartmentId,
        string? DepartmentName,
        int? ProjectId,
        string? ProjectName);

    // IsAdmin = false: chỉ công việc của người được giao thuộc ManagedDepartmentIds hoặc thuộc dự án trong LedProjectIds (BR-RPT-03)
    public record TaskReportCriteria(
        DateOnly From,
        DateOnly To,
        DateTime FromUtc,
        DateTime ToUtc,
        bool IsAdmin,
        IReadOnlyCollection<int> ManagedDepartmentIds,
        IReadOnlyCollection<int> LedProjectIds,
        int? DepartmentId,
        int? ProjectId);

    public record AttendanceRow(int? DepartmentId, Attendance Attendance);

    // Một cuộc họp thuộc báo cáo (BR-RPT-02); Attendances chỉ chứa người đã được điểm danh (khác Unknown)
    public record MeetingReportRow(
        MeetingStatus Status,
        DateTime StartTime,
        DateTime EndTime,
        int? RoomId,
        int? OrganizerDepartmentId,
        List<AttendanceRow> Attendances,
        bool IsRoomBooking = false);

    public record NamedItem(int Id, string Name);

    public interface IReportRepository
    {
        // Công việc thuộc báo cáo theo bộ lọc và phạm vi xem.
        Task<List<TaskReportRow>> GetTasksAsync(TaskReportCriteria criteria);
        // Dự án mà người dùng là trưởng dự án
        Task<List<int>> GetLedProjectIdsAsync(int userId);
        // Danh sách phòng ban (id, tên) cho ô lọc.
        Task<List<NamedItem>> GetDepartmentsAsync();
        // Phòng chưa xóa mềm
        Task<List<NamedItem>> GetRoomsAsync();
        // Cuộc họp Đã lên lịch, Đang họp, Đã kết thúc bắt đầu trong [fromUtc, toUtc)
        Task<List<MeetingReportRow>> GetMeetingsAsync(DateTime fromUtc, DateTime toUtc);
    }
}
