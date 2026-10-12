using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Meetings;
using MeetingAndTaskManagement_API.Repositories.Users;
using MeetingAndTaskManagement_API.Services.Meetings;
using MeetingAndTaskManagement_API.Services.Notifications;
using MeetingAndTaskManagement_API.Services.System;
using MeetingAndTaskManagement_Contracts.DTO.Meetings;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Users
{
    public class UserTransferService : IUserTransferService
    {
        private const string UserEntityType = "User";
        private const string TransferNote = "Chuyển giao khi vô hiệu hóa tài khoản";

        private readonly IUserTransferRepository _transferRepository;
        private readonly IMeetingService _meetingService;
        private readonly INotificationService _notificationService;
        private readonly IActivityLogService _activityLogService;
        private readonly TimeProvider _timeProvider;

        public UserTransferService(
            IUserTransferRepository transferRepository,
            IMeetingService meetingService,
            INotificationService notificationService,
            IActivityLogService activityLogService,
            TimeProvider timeProvider)
        {
            _transferRepository = transferRepository;
            _meetingService = meetingService;
            _notificationService = notificationService;
            _activityLogService = activityLogService;
            _timeProvider = timeProvider;
        }

        // FR-USR-03: liệt kê việc còn tồn trước khi vô hiệu hóa (chỉ Admin, kiểm ở Controller)
        public async Task<UserOpenItemsDTO> GetOpenItemsAsync(int userId)
        {
            await LoadSourceAsync(userId);
            var tasks = await _transferRepository.GetOpenTasksAsync(userId);
            var meetings = await _transferRepository.GetOpenMeetingsAsync(userId);
            var projects = await _transferRepository.GetSoleLeadProjectsAsync(userId);

            return new UserOpenItemsDTO
            {
                Tasks = tasks.Select(t => new OpenTaskItemDTO
                {
                    Id = t.Id,
                    Title = t.Title,
                    Status = t.Status,
                    ProjectName = t.Project?.Name,
                    DueDate = t.DueDate,
                    IsAssignee = t.AssigneeId == userId,
                    IsAssigner = t.AssignerId == userId
                }).ToList(),
                Meetings = meetings.Select(m => new OpenMeetingItemDTO { Id = m.Id, Title = m.Title, StartTime = m.StartTime, Status = m.Status }).ToList(),
                Projects = projects.Select(p => new OpenProjectItemDTO { Id = p.Id, Name = p.Name }).ToList()
            };
        }

        // FR-USR-07, BR-PRJ-03: công việc, cuộc họp, dự án của người bị chuyển giao sang người nhận.
        // Công việc, quyền tổ chức cuộc họp và trưởng dự án được lưu trong một lần; hủy hoặc xóa cuộc họp (nếu chọn Hủy) chạy sau đó
        // qua MeetingService để dùng đúng quy tắc, nên nếu bước này lỗi thì phần chuyển giao trước đó vẫn được giữ
        public async Task<TransferUserResultDTO> TransferAsync(int userId, int adminId, TransferUserRequestDTO request)
        {
            var source = await LoadSourceAsync(userId);
            var recipient = await LoadRecipientAsync(userId, request.ToUserId!.Value);

            var tasks = await _transferRepository.GetOpenTasksAsync(userId);
            var meetings = await _transferRepository.GetOpenMeetingsAsync(userId);
            var projects = await _transferRepository.GetSoleLeadProjectsAsync(userId);

            var cancelling = request.MeetingAction == MeetingTransferAction.Cancel;
            if (cancelling && request.CancelReason == null && meetings.Any(m => m.Status == MeetingStatus.Scheduled))
            {
                throw new AppException(ErrorCodes.ValidationError, "Vui lòng nhập lý do hủy cuộc họp");
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var assignedTasks = new List<WorkTask>();
            foreach (var task in tasks)
            {
                if (task.AssigneeId == userId)
                {
                    AddHistory(task, adminId, TaskHistoryField.AssigneeId, userId.ToString(), recipient.Id.ToString(), now);
                    task.AssigneeId = recipient.Id;
                    assignedTasks.Add(task);
                }
                if (task.AssignerId == userId)
                {
                    task.AssignerId = recipient.Id;
                }
                // BR-TSK-08: người được giao trùng người giao thì yêu cầu duyệt tự tắt
                if (task.AssigneeId == task.AssignerId && task.RequireApproval)
                {
                    AddHistory(task, adminId, TaskHistoryField.RequireApproval, bool.TrueString, bool.FalseString, now);
                    task.RequireApproval = false;
                }
                // BR-TSK-01: người nhận phải là thành viên dự án của công việc
                if (task.Project != null && task.Project.Members.All(m => m.UserId != recipient.Id))
                {
                    task.Project.Members.Add(new ProjectMember { ProjectId = task.Project.Id, UserId = recipient.Id, ProjectRole = ProjectRole.Member, JoinedAt = now });
                }
            }

            if (!cancelling)
            {
                foreach (var meeting in meetings)
                {
                    MoveOrganizer(meeting, userId, recipient.Id, adminId, now);
                }
            }

            foreach (var project in projects)
            {
                var member = project.Members.FirstOrDefault(m => m.UserId == recipient.Id);
                if (member == null)
                {
                    project.Members.Add(new ProjectMember { ProjectId = project.Id, UserId = recipient.Id, ProjectRole = ProjectRole.Lead, JoinedAt = now });
                }
                else
                {
                    member.ProjectRole = ProjectRole.Lead;
                }
            }

            try
            {
                await _transferRepository.SaveChangesAsync();
            }
            catch (ConcurrencyConflictException)
            {
                throw new AppException(ErrorCodes.ConcurrencyConflict);
            }

            var result = new TransferUserResultDTO
            {
                TasksTransferred = tasks.Count,
                ProjectsTransferred = projects.Count,
                MeetingsTransferred = cancelling ? 0 : meetings.Count
            };

            foreach (var task in assignedTasks)
            {
                await _notificationService.NotifyAsync(NotificationTypes.TaskAssigned, new[] { recipient.Id }, adminId,
                    $"Công việc được giao: {task.Title}",
                    $"Bạn nhận công việc \"{task.Title}\" từ {source.FullName}.", "Task", task.Id, $"/Tasks/Details/{task.Id}");
            }
            if (!cancelling)
            {
                foreach (var meeting in meetings)
                {
                    await _notificationService.NotifyAsync(NotificationTypes.MeetingOrganizerChanged, new[] { recipient.Id }, adminId,
                        $"Bạn là người tổ chức mới: {meeting.Title}",
                        $"Bạn nhận quyền tổ chức cuộc họp \"{meeting.Title}\" từ {source.FullName}.", "Meeting", meeting.Id, $"/Meetings/Details/{meeting.Id}");
                }
            }
            else
            {
                await CancelMeetingsAsync(meetings, adminId, request.CancelReason, result);
            }

            await LogAsync(source, recipient, adminId, result);
            return result;
        }

        // FR-USR-07 b: Đã lên lịch → hủy (báo người tham dự); Nháp → xóa hẳn (BR-MTG-14)
        private async Task CancelMeetingsAsync(List<Meeting> meetings, int adminId, string? reason, TransferUserResultDTO result)
        {
            foreach (var meeting in meetings)
            {
                if (meeting.Status == MeetingStatus.Scheduled)
                {
                    await _meetingService.CancelAsync(meeting.Id, adminId, true, meeting.RowVersion,
                        new CancelMeetingRequestDTO { Scope = SeriesScope.This, Reason = reason! });
                    result.MeetingsCancelled++;
                }
                else
                {
                    await _meetingService.DeleteDraftAsync(meeting.Id, adminId, true, meeting.RowVersion);
                    result.DraftsDeleted++;
                }
            }
        }

        // FR-USR-07 b: người nhận thành người tổ chức (và chủ trì nếu người cũ là chủ trì), là người tham dự bắt buộc, đã nhận lời
        private static void MoveOrganizer(Meeting meeting, int fromUserId, int toUserId, int adminId, DateTime now)
        {
            meeting.OrganizerId = toUserId;
            if (meeting.ChairId == fromUserId)
            {
                meeting.ChairId = toUserId;
            }

            var participant = meeting.Participants.FirstOrDefault(p => p.UserId == toUserId);
            if (participant == null)
            {
                meeting.Participants.Add(new MeetingParticipant
                {
                    MeetingId = meeting.Id,
                    UserId = toUserId,
                    IsRequired = true,
                    Response = ParticipantResponse.Accepted,
                    RespondedAt = now,
                    InvitedBy = adminId,
                    InvitedAt = now
                });
            }
            else
            {
                participant.IsRequired = true;
                participant.Response = ParticipantResponse.Accepted;
                participant.RespondedAt ??= now;
            }
        }

        private void AddHistory(WorkTask task, int adminId, TaskHistoryField field, string oldValue, string newValue, DateTime now)
        {
            _transferRepository.AddTaskHistory(new TaskHistory
            {
                TaskId = task.Id,
                UserId = adminId,
                Field = field,
                OldValue = oldValue,
                NewValue = newValue,
                Note = TransferNote,
                ChangedAt = now
            });
        }

        // BR-SYS-01: TASKS_TRANSFERRED cho công việc (và dự án), MEETINGS_TRANSFERRED cho cuộc họp; Detail không chứa dữ liệu nhạy cảm
        private async Task LogAsync(AppUser source, AppUser recipient, int adminId, TransferUserResultDTO result)
        {
            var route = $"từ {source.FullName} sang {recipient.FullName}";
            if (result.TasksTransferred + result.ProjectsTransferred > 0)
            {
                await _activityLogService.LogAsync(ActivityActions.TasksTransferred, adminId, UserEntityType, source.Id,
                    $"{result.TasksTransferred} công việc, {result.ProjectsTransferred} dự án {route}");
            }
            if (result.MeetingsTransferred + result.MeetingsCancelled + result.DraftsDeleted > 0)
            {
                await _activityLogService.LogAsync(ActivityActions.MeetingsTransferred, adminId, UserEntityType, source.Id,
                    $"{result.MeetingsTransferred} chuyển người tổ chức, {result.MeetingsCancelled} hủy, {result.DraftsDeleted} xóa nháp {route}");
            }
        }

        private async Task<AppUser> LoadSourceAsync(int userId)
        {
            var user = await _transferRepository.GetUserAsync(userId);
            if (user == null || user.IsAnonymized)
            {
                throw new AppException(ErrorCodes.NotFound);
            }

            return user;
        }

        // BR-GEN-03: người nhận phải tồn tại, đang hoạt động và khác người bị chuyển giao
        private async Task<AppUser> LoadRecipientAsync(int fromUserId, int toUserId)
        {
            if (toUserId == fromUserId)
            {
                throw new AppException(ErrorCodes.ValidationError, "Người nhận phải khác người bị chuyển giao");
            }

            var recipient = await _transferRepository.GetUserAsync(toUserId);
            if (recipient == null || recipient.IsAnonymized)
            {
                throw new AppException(ErrorCodes.ValidationError, "Người nhận không tồn tại");
            }
            if (!recipient.IsActive)
            {
                throw new AppException(ErrorCodes.UserInactive, extensions: new Dictionary<string, object?> { ["userIds"] = new[] { recipient.Id } });
            }

            return recipient;
        }
    }
}
