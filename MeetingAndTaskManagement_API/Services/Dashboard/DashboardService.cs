using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Dashboard;
using MeetingAndTaskManagement_Contracts.DTO.Dashboard;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Services.Dashboard
{
    public class DashboardService : IDashboardService
    {
        // BR-GEN-01: "hôm nay" theo giờ Việt Nam (UTC+7)
        private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

        // Bốn cột trạng thái của dashboard, không có Đã hủy (BR-RPT-04)
        private static readonly WorkTaskStatus[] ReportedStatuses =
        {
            WorkTaskStatus.Todo, WorkTaskStatus.InProgress, WorkTaskStatus.Review, WorkTaskStatus.Done
        };

        private readonly IDashboardRepository _dashboardRepository;
        private readonly TimeProvider _timeProvider;

        public DashboardService(IDashboardRepository dashboardRepository, TimeProvider timeProvider)
        {
            _dashboardRepository = dashboardRepository;
            _timeProvider = timeProvider;
        }

        // FR-RPT-01, BR-RPT-04: chỉ số liệu của chính người đăng nhập
        public async Task<DashboardDTO> GetAsync(int userId)
        {
            var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime + VietnamOffset);
            // Nửa đêm giờ Việt Nam của hôm nay và ngày mai, đổi sang UTC
            var startOfTodayUtc = today.ToDateTime(TimeOnly.MinValue) - VietnamOffset;
            var startOfTomorrowUtc = startOfTodayUtc.AddDays(1);

            var meetings = await _dashboardRepository.GetMeetingsAsync(userId, startOfTodayUtc, startOfTomorrowUtc);
            var (dueSoon, dueSoonTotal) = await _dashboardRepository.GetOpenTasksDueAsync(userId, today, today.AddDays(1), DashboardDTO.MaxItems);
            var (overdue, overdueTotal) = await _dashboardRepository.GetOverdueTasksAsync(userId, today, DashboardDTO.MaxItems);
            var counts = await _dashboardRepository.CountTasksByStatusAsync(userId);

            return new DashboardDTO
            {
                Today = today,
                TodayMeetings = meetings.Select(m => ToMeetingDTO(m, userId)).ToList(),
                DueSoon = new DashboardTaskListDTO { TotalItems = dueSoonTotal, Items = dueSoon.Select(ToTaskDTO).ToList() },
                Overdue = new DashboardTaskListDTO { TotalItems = overdueTotal, Items = overdue.Select(ToTaskDTO).ToList() },
                TasksByStatus = ReportedStatuses
                    .Select(status => new DashboardStatusCountDTO { Status = status, Count = counts.GetValueOrDefault(status) })
                    .ToList()
            };
        }

        private static DashboardMeetingDTO ToMeetingDTO(Meeting meeting, int userId)
        {
            return new DashboardMeetingDTO
            {
                Id = meeting.Id,
                Title = meeting.Title,
                StartTime = meeting.StartTime,
                EndTime = meeting.EndTime,
                Type = meeting.Type,
                RoomName = meeting.Room?.Name,
                Status = meeting.Status,
                MyResponse = meeting.Participants.First(p => p.UserId == userId).Response
            };
        }

        private static DashboardTaskDTO ToTaskDTO(WorkTask task)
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
