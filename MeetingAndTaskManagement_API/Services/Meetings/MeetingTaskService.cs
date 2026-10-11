using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Meetings;
using MeetingAndTaskManagement_API.Services.Notifications;

using MeetingAndTaskManagement_Contracts.DTO.Meetings;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Meetings
{
    public class MeetingTaskService : IMeetingTaskService
    {
        // BR-GEN-01: ngày tính theo giờ Việt Nam (UTC+7)
        private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

        private readonly IMeetingRepository _meetingRepository;
        private readonly IMeetingTaskRepository _meetingTaskRepository;
        private readonly ILinkableTaskReader _taskReader;
        private readonly INotificationService _notificationService;
        private readonly TimeProvider _timeProvider;

        public MeetingTaskService(
            IMeetingRepository meetingRepository,
            IMeetingTaskRepository meetingTaskRepository,
            ILinkableTaskReader taskReader,
            INotificationService notificationService,
            TimeProvider timeProvider)
        {
            _meetingRepository = meetingRepository;
            _meetingTaskRepository = meetingTaskRepository;
            _taskReader = taskReader;
            _notificationService = notificationService;
            _timeProvider = timeProvider;
        }

        public async Task<List<MeetingTaskDTO>> ListAsync(int meetingId, int userId, bool isAdmin)
        {
            await LoadViewableAsync(meetingId, userId, isAdmin);
            var today = Today();
            var links = await _meetingTaskRepository.ListAsync(meetingId);
            return links.Select(l => ToDTO(l.Task, l.Task.Assignee.FullName, l.LinkedAt, meetingId, today)).ToList();
        }

        public async Task<MeetingTaskDTO> CreateAsync(int meetingId, int userId, bool isAdmin, CreateMeetingTaskRequestDTO request)
        {
            var meeting = await LoadManageableAsync(meetingId, userId, isAdmin);

            // BR-MIN-05: người được giao là người tham dự có phản hồi ≠ Declined (không áp dụng BR-TSK-01)
            var assigneeId = request.AssigneeId!.Value;
            var participant = meeting.Participants.FirstOrDefault(p => p.UserId == assigneeId);
            if (participant == null || participant.Response == ParticipantResponse.Declined)
            {
                throw new AppException(ErrorCodes.AssigneeNotParticipant);
            }
            var assignee = await _meetingTaskRepository.GetUserAsync(assigneeId);
            if (assignee == null || !assignee.IsActive)
            {
                throw new AppException(ErrorCodes.UserInactive);
            }

            // Mặc định là dự án của cuộc họp (BR-MTG-19); có dự án thì người tạo và người được giao phải là thành viên
            var projectId = request.ProjectId ?? meeting.ProjectId;
            if (projectId is int pid)
            {
                var project = await _meetingTaskRepository.GetProjectAsync(pid)
                    ?? throw new AppException(ErrorCodes.ValidationError, "Dự án không tồn tại");
                if (!isAdmin && !await _meetingTaskRepository.IsProjectMemberAsync(pid, userId))
                {
                    throw new AppException(ErrorCodes.Forbidden);
                }
                if (project.IsArchived)
                {
                    throw new AppException(ErrorCodes.ProjectArchived);
                }
                if (!await _meetingTaskRepository.IsProjectMemberAsync(pid, assigneeId))
                {
                    throw new AppException(ErrorCodes.AssigneeNotProjectMember);
                }
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var task = new WorkTask
            {
                Title = request.Title,
                Description = request.Description,
                ProjectId = projectId,
                MeetingId = meetingId,
                AssigneeId = assigneeId,
                AssignerId = userId,
                DueDate = request.DueDate,
                Priority = request.Priority,
                Status = WorkTaskStatus.Todo,
                CreatedBy = userId
            };
            _meetingTaskRepository.AddTask(task);
            _meetingTaskRepository.AddLink(new MeetingTask { MeetingId = meetingId, Task = task, LinkedBy = userId, LinkedAt = now });
            await _meetingTaskRepository.SaveChangesAsync();

            // SRS 7.3 bảng 17: SortOrder mặc định bằng Id, chỉ biết sau khi lưu
            task.SortOrder = task.Id;
            await _meetingTaskRepository.SaveChangesAsync();

            await _notificationService.NotifyAsync(NotificationTypes.TaskAssigned, new[] { assigneeId }, userId,
                $"Bạn được giao việc: {task.Title}",
                $"Công việc \"{task.Title}\" được giao từ cuộc họp \"{meeting.Title}\".",
                "Task", task.Id, $"/Tasks/Details/{task.Id}");

            return ToDTO(task, assignee.FullName, now, meetingId, Today());
        }

        public async Task<MeetingTaskDTO> LinkAsync(int meetingId, int userId, bool isAdmin, int taskId)
        {
            await LoadManageableAsync(meetingId, userId, isAdmin);

            // BR-MIN-06: người liên kết phải xem được công việc (BR-TSK-06); không xem được → 404
            var task = await _taskReader.FindViewableAsync(taskId, userId, isAdmin)
                ?? throw new AppException(ErrorCodes.NotFound);

            var link = await _meetingTaskRepository.FindLinkAsync(meetingId, taskId);
            if (link == null)
            {
                link = new MeetingTask { MeetingId = meetingId, TaskId = taskId, LinkedBy = userId, LinkedAt = _timeProvider.GetUtcNow().UtcDateTime };
                _meetingTaskRepository.AddLink(link);
                await _meetingTaskRepository.SaveChangesAsync();
            }

            return ToDTO(task.Id, task.Title, task.Status, task.Priority, task.AssigneeId, task.AssigneeName, task.DueDate, task.MeetingId == meetingId,
                link.LinkedAt, Today());
        }

        public async Task UnlinkAsync(int meetingId, int userId, bool isAdmin, int taskId)
        {
            await LoadManageableAsync(meetingId, userId, isAdmin);

            var link = await _meetingTaskRepository.FindLinkAsync(meetingId, taskId)
                ?? throw new AppException(ErrorCodes.NotFound);
            _meetingTaskRepository.RemoveLink(link);
            await _meetingTaskRepository.SaveChangesAsync();
        }

        // 404 khi không có hoặc không xem được cuộc họp
        private async Task<Meeting> LoadViewableAsync(int meetingId, int userId, bool isAdmin)
        {
            var meeting = await _meetingRepository.GetByIdAsync(meetingId);
            if (meeting == null || !await MeetingService.CanViewAsync(_meetingRepository, meeting, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.NotFound);
            }
            return meeting;
        }

        // 404 → 403 (chỉ chủ trì, thư ký) → 409 (chỉ khi Đang họp; Đã kết thúc là chỉ đọc, BR-MIN-02)
        private async Task<Meeting> LoadManageableAsync(int meetingId, int userId, bool isAdmin)
        {
            var meeting = await LoadViewableAsync(meetingId, userId, isAdmin);
            if (meeting.ChairId != userId && meeting.SecretaryId != userId)
            {
                throw new AppException(ErrorCodes.Forbidden);
            }
            if (meeting.Status != MeetingStatus.InProgress)
            {
                throw new AppException(ErrorCodes.MeetingNotEditable);
            }
            return meeting;
        }

        private DateOnly Today() => DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime + VietnamOffset);

        private static MeetingTaskDTO ToDTO(WorkTask task, string assigneeName, DateTime linkedAt, int meetingId, DateOnly today) =>
            ToDTO(task.Id, task.Title, task.Status, task.Priority, task.AssigneeId, assigneeName, task.DueDate, task.MeetingId == meetingId, linkedAt, today);

        private static MeetingTaskDTO ToDTO(int taskId, string title, WorkTaskStatus status, TaskPriority priority, int assigneeId, string assigneeName,
            DateOnly? dueDate, bool createdInMeeting, DateTime linkedAt, DateOnly today) => new()
        {
            TaskId = taskId,
            Title = title,
            Status = status,
            Priority = priority,
            AssigneeId = assigneeId,
            AssigneeName = assigneeName,
            DueDate = dueDate,
            IsOverdue = dueDate is { } due && due < today && status is not (WorkTaskStatus.Done or WorkTaskStatus.Cancelled),
            CreatedInMeeting = createdInMeeting,
            LinkedAt = linkedAt
        };
    }
}
