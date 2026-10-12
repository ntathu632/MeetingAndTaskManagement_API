using MeetingAndTaskManagement_Contracts.DTO.Reports;

namespace MeetingAndTaskManagement_API.Services.Reports
{
    public interface IReportService
    {
        Task<TaskReportDTO> GetTaskReportAsync(int userId, bool isAdmin, TaskReportQueryDTO query);
        Task<MeetingReportDTO> GetMeetingReportAsync(int userId, bool isAdmin, MeetingReportQueryDTO query);
        Task<RoomReportDTO> GetRoomReportAsync(bool isAdmin, RoomReportQueryDTO query);
    }
}
