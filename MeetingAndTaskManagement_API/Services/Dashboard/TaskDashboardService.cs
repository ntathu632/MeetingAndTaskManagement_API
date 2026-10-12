using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Dashboard;
using MeetingAndTaskManagement_Contracts.DTO.Dashboard;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Services.Dashboard
{
    public interface ITaskDashboardService
    {
        Task<TaskDashboardDTO> GetAsync(int userId);
    }

    public class TaskDashboardService : ITaskDashboardService
    {
        // BR-GEN-01: "hôm nay" theo giờ Việt Nam (UTC+7)
        private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

        // Bốn cột trạng thái của dashboard, không có Đã hủy (BR-RPT-04)
        private static readonly WorkTaskStatus[] ReportedStatuses =
        {
            WorkTaskStatus.Todo, WorkTaskStatus.InProgress, WorkTaskStatus.Review, WorkTaskStatus.Done
        };

        private readonly ITaskDashboardRepository _repository;
        private readonly TimeProvider _timeProvider;

        public TaskDashboardService(ITaskDashboardRepository repository, TimeProvider timeProvider)
        {
            _repository = repository;
            _timeProvider = timeProvider;
        }

        // FR-RPT-01, BR-RPT-04: chỉ số liệu của chính người đăng nhập
        public async Task<TaskDashboardDTO> GetAsync(int userId)
        {
            var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime + VietnamOffset);
            var (dueSoon, dueSoonTotal) = await _repository.GetOpenTasksDueAsync(userId, today, today.AddDays(1), TaskDashboardDTO.MaxItems);
            var (overdue, overdueTotal) = await _repository.GetOverdueTasksAsync(userId, today, TaskDashboardDTO.MaxItems);
            var counts = await _repository.CountTasksByStatusAsync(userId);

            return new TaskDashboardDTO
            {
                Today = today,
                DueSoon = new DashboardTaskListDTO { TotalItems = dueSoonTotal, Items = dueSoon.Select(ToDTO).ToList() },
                Overdue = new DashboardTaskListDTO { TotalItems = overdueTotal, Items = overdue.Select(ToDTO).ToList() },
                TasksByStatus = ReportedStatuses
                    .Select(status => new DashboardStatusCountDTO { Status = status, Count = counts.GetValueOrDefault(status) })
                    .ToList()
            };
        }

        private static DashboardTaskDTO ToDTO(WorkTask task)
        {
            return new DashboardTaskDTO
            {
                Id = task.Id,
                Title = task.Title,
                ProjectName = task.Project?.Name,
                DueDate = task.DueDate,
                Priority = task.Priority,
                Status = task.Status,
                Progress = task.Progress
            };
        }
    }
}
