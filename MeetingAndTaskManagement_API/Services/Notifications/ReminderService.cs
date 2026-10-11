using MeetingAndTaskManagement_API.Repositories.Notifications;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Services.Notifications
{
    public class ReminderService : IReminderService
    {
        // BR-GEN-01: ngày giờ tính theo Việt Nam (UTC+7)
        private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
        // BR-NTF-03: nhắc hạn chót lúc 08:00 giờ Việt Nam
        private static readonly TimeSpan DailyReminderTime = TimeSpan.FromHours(8);
        // Thời gian nhắc họp lớn nhất người dùng chọn được (FR-NTF-06)
        private static readonly TimeSpan MaxMeetingReminder = TimeSpan.FromMinutes(60);

        private readonly IReminderRepository _repository;
        private readonly INotificationService _notificationService;

        public ReminderService(IReminderRepository repository, INotificationService notificationService)
        {
            _repository = repository;
            _notificationService = notificationService;
        }

        public async Task<int> RunAsync(DateTime nowUtc)
        {
            return await RemindMeetingsAsync(nowUtc) + await RemindTaskDeadlinesAsync(nowUtc);
        }

        // BR-NTF-02: từ StartTime − thời gian nhắc của từng người cho tới khi họp bắt đầu; mỗi (người, cuộc họp, thời điểm nhắc) đúng một lần.
        // Cuộc họp dời giờ thì thời điểm nhắc đổi nên nhắc mới vẫn được tạo, còn nhắc cho giờ cũ không còn thỏa điều kiện
        private async Task<int> RemindMeetingsAsync(DateTime nowUtc)
        {
            var created = 0;
            var candidates = await _repository.GetMeetingCandidatesAsync(nowUtc, nowUtc.Add(MaxMeetingReminder));
            foreach (var candidate in candidates)
            {
                var remindAt = candidate.StartTime.AddMinutes(-candidate.ReminderMinutes);
                if (remindAt > nowUtc || !await _repository.TryLogAsync(candidate.UserId, NotificationTypes.MeetingReminder, candidate.MeetingId, remindAt, nowUtc))
                {
                    continue;
                }

                var start = candidate.StartTime + VietnamOffset;
                var room = string.IsNullOrWhiteSpace(candidate.RoomName) ? string.Empty : $" tại {candidate.RoomName}";
                await _notificationService.NotifyAsync(NotificationTypes.MeetingReminder, new[] { candidate.UserId }, null,
                    $"Sắp đến giờ họp: {candidate.Title}",
                    $"Cuộc họp \"{candidate.Title}\" sẽ bắt đầu lúc {start:HH:mm dd/MM/yyyy}{room}.",
                    "Meeting", candidate.MeetingId, $"/Meetings/Details/{candidate.MeetingId}");
                created++;
            }
            return created;
        }

        // BR-NTF-03: từ 08:00 mỗi ngày, TASK_DUE_SOON cho công việc có hạn chót là ngày mai, TASK_OVERDUE cho công việc có hạn chót là hôm qua.
        // Chạy lại sau 08:00 (ví dụ máy chủ khởi động muộn) vẫn bù các nhắc còn thiếu của ngày đó
        private async Task<int> RemindTaskDeadlinesAsync(DateTime nowUtc)
        {
            var nowVietnam = nowUtc + VietnamOffset;
            if (nowVietnam.TimeOfDay < DailyReminderTime)
            {
                return 0;
            }

            var today = DateOnly.FromDateTime(nowVietnam);
            var created = 0;

            foreach (var task in await _repository.GetTasksDueOnAsync(today.AddDays(1)))
            {
                created += await RemindTaskAsync(task, NotificationTypes.TaskDueSoon, new[] { task.AssigneeId }, nowUtc,
                    $"Sắp đến hạn: {task.Title}", $"Công việc \"{task.Title}\" đến hạn vào ngày mai ({task.DueDate:dd/MM/yyyy}).");
            }
            foreach (var task in await _repository.GetTasksDueOnAsync(today.AddDays(-1)))
            {
                created += await RemindTaskAsync(task, NotificationTypes.TaskOverdue, new[] { task.AssigneeId, task.AssignerId }.Distinct(), nowUtc,
                    $"Quá hạn: {task.Title}", $"Công việc \"{task.Title}\" đã quá hạn từ ngày {task.DueDate:dd/MM/yyyy}.");
            }
            return created;
        }

        private async Task<int> RemindTaskAsync(TaskReminderCandidate task, string type, IEnumerable<int> recipients, DateTime nowUtc, string title, string message)
        {
            // SRS 7.3 bảng 28: ScheduledFor là hạn chót quy về 00:00 UTC, nên mỗi giá trị hạn chót chỉ nhắc một lần
            var scheduledFor = DateTime.SpecifyKind(task.DueDate.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
            var created = 0;
            foreach (var userId in recipients)
            {
                if (!await _repository.TryLogAsync(userId, type, task.TaskId, scheduledFor, nowUtc))
                {
                    continue;
                }

                await _notificationService.NotifyAsync(type, new[] { userId }, null, title, message, "Task", task.TaskId, $"/Tasks/Details/{task.TaskId}");
                created++;
            }
            return created;
        }
    }
}
