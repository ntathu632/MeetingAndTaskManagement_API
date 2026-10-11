using MeetingAndTaskManagement_Contracts.DTO.Dashboard;

namespace MeetingAndTaskManagement_API.Services.Dashboard
{
    public interface IDashboardService
    {
        Task<DashboardDTO> GetAsync(int userId);
    }
}
