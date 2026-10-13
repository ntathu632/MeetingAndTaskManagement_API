using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Meetings;
using MeetingAndTaskManagement_API.Repositories.Tasks;
using MeetingAndTaskManagement_API.Services.Notifications;
using MeetingAndTaskManagement_API.Services.System;
using MeetingAndTaskManagement_API.Services.Users;
using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Labels;
using MeetingAndTaskManagement_Contracts.DTO.Tasks;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Tasks
{
    public class TaskService : ITaskService
    {
        private const string EntityType = "Task";

        // BR-GEN-01: "hôm nay" theo giờ Việt Nam (UTC+7)
        private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

        // FR-TSK-07: bốn cột của bảng Kanban
        private static readonly WorkTaskStatus[] BoardColumns =
        {
            WorkTaskStatus.Todo, WorkTaskStatus.InProgress, WorkTaskStatus.Review, WorkTaskStatus.Done
        };

        private readonly ITaskRepository _taskRepository;
        private readonly IDepartmentService _departmentService;
        private readonly IActivityLogService _activityLogService;
        private readonly INotificationService _notificationService;
        private readonly TimeProvider _timeProvider;

        public TaskService(
            ITaskRepository taskRepository,
            IDepartmentService departmentService,
            IActivityLogService activityLogService,
            INotificationService notificationService,
            TimeProvider timeProvider)
        {
            _taskRepository = taskRepository;
            _departmentService = departmentService;
            _activityLogService = activityLogService;
            _notificationService = notificationService;
            _timeProvider = timeProvider;
        }

        // FR-TSK-08, 09: chỉ trả công việc người dùng xem được (BR-TSK-06)
        public async Task<PagedResultDTO<TaskListItemDTO>> GetListAsync(int userId, bool isAdmin, TaskQueryDTO query)
        {
            var page = query.Page < 1 ? 1 : query.Page;
            var pageSize = query.PageSize < 1 ? TaskQueryDTO.DefaultPageSize : Math.Min(query.PageSize, TaskQueryDTO.MaxPageSize);

            if (query.Scope == TaskListScope.Project && query.ProjectId == null)
            {
                throw new AppException(ErrorCodes.ValidationError, "Vui lòng chọn dự án");
            }
            if (query.Scope == TaskListScope.Meeting && query.MeetingId == null)
            {
                throw new AppException(ErrorCodes.ValidationError, "Vui lòng chọn cuộc họp");
            }
            if (query.DueFrom != null && query.DueTo != null && query.DueTo < query.DueFrom)
            {
                throw new AppException(ErrorCodes.ValidationError, "Hạn chót đến ngày không được trước từ ngày");
            }

            var managedIds = isAdmin ? new List<int>() : await _departmentService.GetManagedDepartmentIdsAsync(userId);
            var today = Today();
            var criteria = new TaskSearchCriteria(
                userId,
                isAdmin,
                managedIds,
                query.Scope,
                query.ProjectId,
                query.MeetingId,
                query.Status,
                query.Priority,
                query.DueFrom,
                query.DueTo,
                query.Overdue,
                query.NoDueDate,
                query.Keyword,
                today,
                ParseSortField(query.SortBy),
                ParseDescending(query.SortDir),
                page,
                pageSize,
                query.Completed);

            var (items, totalItems) = await _taskRepository.SearchAsync(criteria);
            return new PagedResultDTO<TaskListItemDTO>
            {
                Items = items.Select(t => ToListItemDTO(t, today)).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                TotalPages = (int)Math.Ceiling(totalItems / (double)pageSize)
            };
        }

        // Không xem được thì 404 (BR-TSK-06)
        public async Task<TaskGetResult> GetAsync(int id, int userId, bool isAdmin)
        {
            var task = await _taskRepository.GetByIdAsync(id);
            if (task == null || !await CanViewAsync(task, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.NotFound);
            }

            var checklist = await _taskRepository.GetChecklistAsync(id);
            return new TaskGetResult(ToDTO(task, checklist, userId, isAdmin, Today()), ToETag(task.RowVersion));
        }

        // FR-TSK-01, 02: người theo dõi và nhãn làm cùng FR-TSK-12, FR-TSK-15
        public async Task<TaskGetResult> CreateAsync(int userId, bool isAdmin, SaveTaskRequestDTO request)
        {
            ValidateDates(request);
            var assignee = await LoadAssigneeAsync(request.AssigneeId!.Value);
            ValidateApproval(request.RequireApproval, assignee.Id == userId);

            var project = await LoadProjectForWriteAsync(request.ProjectId, userId, isAdmin);
            await EnsureAssigneeInScopeAsync(userId, isAdmin, assignee, project);

            var task = new WorkTask
            {
                Title = request.Title,
                Description = request.Description,
                ProjectId = request.ProjectId,
                AssigneeId = assignee.Id,
                AssignerId = userId,
                StartDate = request.StartDate,
                DueDate = request.DueDate,
                Priority = request.Priority,
                Status = WorkTaskStatus.Todo,
                RequireApproval = request.RequireApproval
            };
            _taskRepository.Add(task);
            await SaveAsync();

            // SRS 7.3 bảng 17: SortOrder mặc định bằng Id, chỉ biết sau khi lưu
            task.SortOrder = task.Id;
            await SaveAsync();
            await NotifyAssignedAsync(task, userId);

            return await GetAsync(task.Id, userId, isAdmin);
        }

        // FR-TSK-03, BR-TSK-07: người giao, trưởng dự án hoặc Admin; không sửa công việc đã Done, Cancelled hoặc thuộc dự án đã lưu trữ.
        // Người được giao mới nhận TASK_ASSIGNED; các thay đổi khác gửi TASK_UPDATED (bảng 6.15). Chưa làm: người theo dõi và nhãn
        public async Task<TaskGetResult> UpdateAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, SaveTaskRequestDTO request)
        {
            var task = await LoadForWriteAsync(id, userId, isAdmin);
            var canEdit = IsAssigner(task, userId) || IsProjectLead(task, userId) || isAdmin;
            if (!canEdit)
            {
                throw new AppException(ErrorCodes.Forbidden);
            }
            if (task.Status is WorkTaskStatus.Done or WorkTaskStatus.Cancelled)
            {
                throw new AppException(ErrorCodes.TaskClosed);
            }
            EnsureRowVersion(task, expectedRowVersion);
            ValidateDates(request);

            var adminOverride = IsAdminOverride(task, userId, isAdmin);
            var newAssigneeId = request.AssigneeId!.Value;
            var assigneeChanged = newAssigneeId != task.AssigneeId;
            var assignee = assigneeChanged ? await LoadAssigneeAsync(newAssigneeId) : task.Assignee;

            // BR-TSK-08: đổi người được giao thành chính người giao thì yêu cầu duyệt tự tắt
            var requireApproval = request.RequireApproval;
            if (assigneeChanged && newAssigneeId == task.AssignerId)
            {
                requireApproval = false;
            }
            else
            {
                ValidateApproval(requireApproval, newAssigneeId == task.AssignerId);
            }
            if (requireApproval != task.RequireApproval && task.Status is not (WorkTaskStatus.Todo or WorkTaskStatus.InProgress))
            {
                throw new AppException(ErrorCodes.ValidationError, "Chỉ đổi yêu cầu duyệt khi công việc ở trạng thái Cần làm hoặc Đang làm");
            }

            // BR-TSK-01, BR-TSK-07: phạm vi giao việc tính theo vai trò của người sửa, trên dự án sau khi sửa
            var projectChanged = request.ProjectId != task.ProjectId;
            var project = projectChanged
                ? await LoadProjectForWriteAsync(request.ProjectId, userId, isAdmin)
                : task.Project;
            if (assigneeChanged || projectChanged)
            {
                await EnsureAssigneeInScopeAsync(userId, isAdmin, assignee, project);
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            // Tên các thuộc tính đã đổi (trừ người được giao), dùng cho nội dung thông báo TASK_UPDATED
            var changedLabels = new List<string>();
            void Track(TaskHistoryField field, string label, string? oldValue, string? newValue)
            {
                if (Record(task, userId, field, oldValue, newValue, null, now))
                {
                    changedLabels.Add(label);
                }
            }

            Track(TaskHistoryField.Title, "tiêu đề", task.Title, request.Title);
            Track(TaskHistoryField.Description, "mô tả", task.Description, request.Description);
            Track(TaskHistoryField.ProjectId, "dự án", task.ProjectId?.ToString(), request.ProjectId?.ToString());
            Record(task, userId, TaskHistoryField.AssigneeId, task.AssigneeId.ToString(), newAssigneeId.ToString(), null, now);
            Track(TaskHistoryField.StartDate, "ngày bắt đầu", task.StartDate?.ToString("yyyy-MM-dd"), request.StartDate?.ToString("yyyy-MM-dd"));
            Track(TaskHistoryField.DueDate, "hạn chót", task.DueDate?.ToString("yyyy-MM-dd"), request.DueDate?.ToString("yyyy-MM-dd"));
            Track(TaskHistoryField.Priority, "độ ưu tiên", task.Priority.ToString(), request.Priority.ToString());
            Track(TaskHistoryField.RequireApproval, "yêu cầu duyệt", task.RequireApproval.ToString(), requireApproval.ToString());

            task.Title = request.Title;
            task.Description = request.Description;
            task.ProjectId = request.ProjectId;
            task.AssigneeId = newAssigneeId;
            task.StartDate = request.StartDate;
            task.DueDate = request.DueDate;
            task.Priority = request.Priority;
            task.RequireApproval = requireApproval;
            await SaveAsync();
            await LogOverrideAsync(adminOverride, userId, task.Id, "Sửa công việc");

            if (assigneeChanged)
            {
                await NotifyAssignedAsync(task, userId);
            }
            if (changedLabels.Count > 0)
            {
                // Người được giao mới đã nhận TASK_ASSIGNED nên không báo thêm TASK_UPDATED
                var recipients = (assigneeChanged ? new[] { task.AssignerId } : new[] { task.AssignerId, task.AssigneeId })
                    .Concat(WatcherIds(task));
                await NotifyAsync(NotificationTypes.TaskUpdated, recipients, userId, task,
                    $"Công việc được cập nhật: {task.Title}",
                    $"Công việc \"{task.Title}\" vừa được cập nhật: {string.Join(", ", changedLabels)}.");
            }

            return await GetAsync(id, userId, isAdmin);
        }

        // FR-TSK-04, BR-TSK-02, BR-TSK-03, bảng 6.14. T5, T6 (duyệt) làm ở ReviewAsync
        public async Task<TaskGetResult> SetCompletionAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, bool completed)
        {
            var task = await LoadForWriteAsync(id, userId, isAdmin);
            EnsureRowVersion(task, expectedRowVersion);
            if (task.AssigneeId != userId && !IsAssigner(task, userId) && !IsProjectLead(task, userId) && !isAdmin)
            {
                throw new AppException(ErrorCodes.Forbidden);
            }
            if (task.Status == WorkTaskStatus.Cancelled)
            {
                throw new AppException(ErrorCodes.TaskClosed);
            }
            var target = completed ? WorkTaskStatus.Done : WorkTaskStatus.Todo;
            if (task.Status != target)
            {
                var now = _timeProvider.GetUtcNow().UtcDateTime;
                var oldStatus = task.Status;
                Record(task, userId, TaskHistoryField.Status, oldStatus.ToString(), target.ToString(), null, now);
                task.Status = target;
                task.RequireApproval = false;
                task.Progress = completed ? (byte)100 : (byte)0;
                task.CompletedAt = completed ? now : null;
                await SaveAsync();
                await LogOverrideAsync(IsAdminOverride(task, userId, isAdmin), userId, task.Id, "Đánh dấu công việc");
                await NotifyStatusChangedAsync(task, userId, oldStatus, null);
            }
            return await GetAsync(id, userId, isAdmin);
        }

        public async Task<TaskGetResult> ChangeStatusAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, ChangeTaskStatusRequestDTO request)
        {
            var task = await LoadForWriteAsync(id, userId, isAdmin);
            EnsureRowVersion(task, expectedRowVersion);

            var target = request.Status!.Value;
            var isAssignee = task.AssigneeId == userId;
            var isAssignerLike = IsAssigner(task, userId) || IsProjectLead(task, userId) || isAdmin;
            switch (EvaluateTransition(task, target, isAssignee, isAssignerLike))
            {
                case TransitionResult.Invalid:
                    throw new AppException(ErrorCodes.InvalidStatusTransition);
                case TransitionResult.Forbidden:
                    throw new AppException(ErrorCodes.Forbidden);
            }

            // Hủy và mở lại công việc đã xong phải có lý do
            var reasonRequired = target == WorkTaskStatus.Cancelled || (task.Status == WorkTaskStatus.Done && target == WorkTaskStatus.InProgress);
            if (reasonRequired && request.Reason == null)
            {
                throw new AppException(ErrorCodes.ValidationError, "Vui lòng nhập lý do");
            }

            var adminOverride = IsAdminOverride(task, userId, isAdmin);
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var oldStatus = task.Status;
            Record(task, userId, TaskHistoryField.Status, oldStatus.ToString(), target.ToString(), request.Reason, now);

            // BR-TSK-03
            if (target == WorkTaskStatus.Done)
            {
                Record(task, userId, TaskHistoryField.Progress, task.Progress.ToString(), "100", null, now);
                task.Progress = 100;
                task.CompletedAt = now;
            }
            else if (oldStatus == WorkTaskStatus.Done)
            {
                task.CompletedAt = null;
            }
            task.CancelReason = target == WorkTaskStatus.Cancelled ? request.Reason : null;
            task.Status = target;
            await SaveAsync();
            await LogOverrideAsync(adminOverride, userId, task.Id, $"Đổi trạng thái công việc từ {oldStatus} sang {target}");
            await NotifyStatusChangedAsync(task, userId, oldStatus, request.Reason);

            return await GetAsync(id, userId, isAdmin);
        }

        // FR-TSK-05, bảng 6.14 T5, T6: chỉ người giao duyệt, Admin không duyệt thay (mục 3)
        public async Task<TaskGetResult> ReviewAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, ReviewTaskRequestDTO request)
        {
            var task = await LoadForWriteAsync(id, userId, isAdmin);
            if (!IsAssigner(task, userId))
            {
                throw new AppException(ErrorCodes.Forbidden);
            }
            EnsureRowVersion(task, expectedRowVersion);
            if (task.Status != WorkTaskStatus.Review)
            {
                throw new AppException(ErrorCodes.InvalidStatusTransition);
            }

            var approved = request.Approved!.Value;
            if (!approved && request.Note == null)
            {
                throw new AppException(ErrorCodes.ValidationError, "Vui lòng nhập lý do trả lại");
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var target = approved ? WorkTaskStatus.Done : WorkTaskStatus.InProgress;
            Record(task, userId, TaskHistoryField.Status, task.Status.ToString(), target.ToString(), request.Note, now);

            // BR-TSK-03
            if (approved)
            {
                Record(task, userId, TaskHistoryField.Progress, task.Progress.ToString(), "100", null, now);
                task.Progress = 100;
                task.CompletedAt = now;
            }
            task.Status = target;
            await SaveAsync();
            await NotifyAsync(NotificationTypes.TaskReviewed, new[] { task.AssigneeId }, userId, task,
                approved ? $"Công việc được chấp nhận: {task.Title}" : $"Công việc bị trả lại: {task.Title}",
                approved
                    ? $"Công việc \"{task.Title}\" đã được người giao chấp nhận."
                    : $"Công việc \"{task.Title}\" bị trả lại. Lý do: {request.Note}");

            return await GetAsync(id, userId, isAdmin);
        }

        // FR-TSK-06: chỉ người được giao, Admin không cập nhật thay (mục 3); công việc chưa Hoàn thành, chưa Hủy
        public async Task<TaskGetResult> UpdateProgressAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, UpdateTaskProgressRequestDTO request)
        {
            var task = await LoadForWriteAsync(id, userId, isAdmin);
            if (task.AssigneeId != userId)
            {
                throw new AppException(ErrorCodes.Forbidden);
            }
            if (task.Status is WorkTaskStatus.Done or WorkTaskStatus.Cancelled)
            {
                throw new AppException(ErrorCodes.TaskClosed);
            }
            EnsureRowVersion(task, expectedRowVersion);

            var progress = (byte)request.Progress!.Value;
            Record(task, userId, TaskHistoryField.Progress, task.Progress.ToString(), progress.ToString(), null, _timeProvider.GetUtcNow().UtcDateTime);
            task.Progress = progress;
            await SaveAsync();

            return await GetAsync(id, userId, isAdmin);
        }

        // FR-TSK-14: người xem được công việc xem lịch sử thay đổi thuộc tính (BR-TSK-09), mới nhất trước
        public async Task<PagedResultDTO<TaskHistoryDTO>> GetHistoryAsync(int id, int userId, bool isAdmin, int page, int pageSize)
        {
            var task = await _taskRepository.GetByIdAsync(id);
            if (task == null || !await CanViewAsync(task, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.NotFound);
            }

            page = page < 1 ? 1 : page;
            pageSize = pageSize < 1 ? TaskQueryDTO.DefaultPageSize : Math.Min(pageSize, TaskQueryDTO.MaxPageSize);
            var (items, totalItems) = await _taskRepository.GetHistoriesAsync(id, page, pageSize);

            var userNames = (await _taskRepository.GetUsersAsync(ReferencedIds(items, TaskHistoryField.AssigneeId)))
                .ToDictionary(u => u.Id, DisplayName);
            // Tên dự án chỉ hiện với thành viên dự án và Admin (SRS 3B.2)
            var projectNames = (await _taskRepository.GetProjectsAsync(ReferencedIds(items, TaskHistoryField.ProjectId)))
                .ToDictionary(p => p.Id, p => isAdmin || p.Members.Any(m => m.UserId == userId) ? p.Name : "Dự án khác");

            return new PagedResultDTO<TaskHistoryDTO>
            {
                Items = items.Select(h => ToHistoryDTO(h, userNames, projectNames)).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                TotalPages = (int)Math.Ceiling(totalItems / (double)pageSize)
            };
        }

        // Các id người dùng hoặc dự án xuất hiện ở giá trị cũ, mới của một loại thay đổi
        private static List<int> ReferencedIds(IEnumerable<TaskHistory> histories, TaskHistoryField field)
        {
            return histories
                .Where(h => h.Field == field)
                .SelectMany(h => new[] { h.OldValue, h.NewValue })
                .Where(value => int.TryParse(value, out _))
                .Select(value => int.Parse(value!))
                .Distinct()
                .ToList();
        }

        private static TaskHistoryDTO ToHistoryDTO(TaskHistory history, Dictionary<int, string> userNames, Dictionary<int, string> projectNames)
        {
            var names = history.Field switch
            {
                TaskHistoryField.AssigneeId => userNames,
                TaskHistoryField.ProjectId => projectNames,
                _ => null
            };

            return new TaskHistoryDTO
            {
                Id = history.Id,
                Field = history.Field,
                OldValue = history.OldValue,
                NewValue = history.NewValue,
                OldName = NameOf(names, history.OldValue),
                NewName = NameOf(names, history.NewValue),
                Note = history.Note,
                ChangedAt = history.ChangedAt,
                User = ToUserDTO(history.User)
            };
        }

        private static string? NameOf(Dictionary<int, string>? names, string? value)
        {
            return names != null && int.TryParse(value, out var id) && names.TryGetValue(id, out var name) ? name : null;
        }

        // FR-TSK-13, SRS 3B.3: người xem được công việc tải tệp lên; người giao và Admin xóa được mọi tệp, người khác chỉ xóa tệp của mình
        // (AttachmentService xử lý). Dự án đã lưu trữ chặn mọi thao tác ghi (BR-PRJ-05)
        public async Task<(bool CanUpload, bool CanDeleteAny)?> GetAttachmentAccessAsync(int taskId, int userId, bool isAdmin)
        {
            var task = await _taskRepository.GetByIdAsync(taskId);
            if (task == null || !await CanViewAsync(task, userId, isAdmin))
            {
                return null;
            }
            if (task.Project is { IsArchived: true })
            {
                return (false, false);
            }

            return (true, IsAssigner(task, userId) || isAdmin);
        }

        // FR-TSK-11: người xem được công việc xem bình luận, cũ nhất trước
        public async Task<PagedResultDTO<TaskCommentDTO>> GetCommentsAsync(int taskId, int userId, bool isAdmin, int page, int pageSize)
        {
            var task = await _taskRepository.GetByIdAsync(taskId);
            if (task == null || !await CanViewAsync(task, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.NotFound);
            }

            page = page < 1 ? 1 : page;
            pageSize = pageSize < 1 ? TaskQueryDTO.DefaultPageSize : Math.Min(pageSize, TaskQueryDTO.MaxPageSize);
            var (items, totalItems) = await _taskRepository.GetCommentsAsync(taskId, page, pageSize);
            var archived = task.Project is { IsArchived: true };

            return new PagedResultDTO<TaskCommentDTO>
            {
                Items = items.Select(c => ToCommentDTO(c, userId, archived)).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                TotalPages = (int)Math.Ceiling(totalItems / (double)pageSize)
            };
        }

        // FR-TSK-11, BR-TSK-10: người xem được công việc bình luận; người được nhắc tên nhận TASK_MENTIONED,
        // người giao, người được giao, người theo dõi (trừ người đã được nhắc) nhận TASK_COMMENTED
        public async Task<TaskCommentDTO> AddCommentAsync(int taskId, int userId, bool isAdmin, SaveTaskCommentRequestDTO request)
        {
            var task = await LoadForWriteAsync(taskId, userId, isAdmin);
            var mentioned = await ResolveMentionsAsync(task, request.MentionedUserIds);

            var comment = new TaskComment
            {
                TaskId = task.Id,
                UserId = userId,
                Content = request.Content,
                CreatedAt = _timeProvider.GetUtcNow().UtcDateTime
            };
            foreach (var user in mentioned)
            {
                comment.Mentions.Add(new CommentMention { UserId = user.Id });
            }
            var adminOverride = IsAdminOverride(task, userId, isAdmin);
            _taskRepository.AddComment(comment);
            await SaveAsync();
            await LogOverrideAsync(adminOverride, userId, task.Id, "Bình luận công việc");

            var author = await _taskRepository.GetUserAsync(userId);
            var authorName = author == null ? "Một người dùng" : DisplayName(author);
            var snippet = Snippet(comment.Content);
            var mentionedIds = mentioned.Select(u => u.Id).ToList();
            await NotifyAsync(NotificationTypes.TaskMentioned, mentionedIds, userId, task,
                $"Bạn được nhắc đến: {task.Title}",
                $"{authorName} nhắc đến bạn trong công việc \"{task.Title}\": {snippet}");
            var commentedRecipients = new[] { task.AssignerId, task.AssigneeId }.Concat(WatcherIds(task)).Except(mentionedIds);
            await NotifyAsync(NotificationTypes.TaskCommented, commentedRecipients, userId, task,
                $"Bình luận mới: {task.Title}",
                $"{authorName} bình luận trong công việc \"{task.Title}\": {snippet}");

            return ToCommentDTO(comment, mentioned, author, userId, false);
        }

        // FR-TSK-11, BR-TSK-10: chỉ người viết sửa bình luận của mình (kể cả Admin cũng không sửa thay); người mới được nhắc nhận TASK_MENTIONED
        public async Task<TaskCommentDTO> UpdateCommentAsync(int taskId, int commentId, int userId, bool isAdmin, SaveTaskCommentRequestDTO request)
        {
            var task = await LoadForWriteAsync(taskId, userId, isAdmin);
            var comment = await _taskRepository.GetCommentAsync(taskId, commentId) ?? throw new AppException(ErrorCodes.NotFound);
            if (comment.UserId != userId)
            {
                throw new AppException(ErrorCodes.Forbidden);
            }

            var mentioned = await ResolveMentionsAsync(task, request.MentionedUserIds);
            var previousIds = comment.Mentions.Select(m => m.UserId).ToHashSet();
            var mentionedIds = mentioned.Select(u => u.Id).ToHashSet();
            foreach (var removed in comment.Mentions.Where(m => !mentionedIds.Contains(m.UserId)).ToList())
            {
                comment.Mentions.Remove(removed);
            }
            foreach (var added in mentioned.Where(u => !previousIds.Contains(u.Id)))
            {
                comment.Mentions.Add(new CommentMention { UserId = added.Id });
            }

            var adminOverride = IsAdminOverride(task, userId, isAdmin);
            comment.Content = request.Content;
            comment.EditedAt = _timeProvider.GetUtcNow().UtcDateTime;
            await SaveAsync();
            await LogOverrideAsync(adminOverride, userId, task.Id, "Sửa bình luận công việc");

            await NotifyAsync(NotificationTypes.TaskMentioned, mentioned.Select(u => u.Id).Where(id => !previousIds.Contains(id)), userId, task,
                $"Bạn được nhắc đến: {task.Title}",
                $"{DisplayName(comment.User)} nhắc đến bạn trong công việc \"{task.Title}\": {Snippet(comment.Content)}");

            return ToCommentDTO(comment, mentioned, comment.User, userId, false);
        }

        // FR-TSK-11, BR-TSK-10: chỉ người viết xóa (mềm) bình luận của mình
        public async Task DeleteCommentAsync(int taskId, int commentId, int userId, bool isAdmin)
        {
            var task = await LoadForWriteAsync(taskId, userId, isAdmin);
            var comment = await _taskRepository.GetCommentAsync(taskId, commentId) ?? throw new AppException(ErrorCodes.NotFound);
            if (comment.UserId != userId)
            {
                throw new AppException(ErrorCodes.Forbidden);
            }

            var adminOverride = IsAdminOverride(task, userId, isAdmin);
            comment.IsDeleted = true;
            await SaveAsync();
            await LogOverrideAsync(adminOverride, userId, task.Id, "Xóa bình luận công việc");
        }

        // BR-TSK-10: người được nhắc tên phải đang hoạt động và xem được công việc (BR-TSK-06), nếu không thì bị bỏ qua
        private async Task<List<AppUser>> ResolveMentionsAsync(WorkTask task, IEnumerable<int> requestedIds)
        {
            var ids = requestedIds.Distinct().ToList();
            if (ids.Count == 0)
            {
                return new List<AppUser>();
            }

            var users = (await _taskRepository.GetUsersAsync(ids)).Where(u => u.IsActive && !u.IsAnonymized).ToList();
            var adminIds = await _taskRepository.GetAdminUserIdsAsync(users.Select(u => u.Id).ToList());
            var viewable = new List<AppUser>();
            foreach (var user in users)
            {
                if (await CanViewAsync(task, user.Id, adminIds.Contains(user.Id)))
                {
                    viewable.Add(user);
                }
            }

            return viewable;
        }

        private static string Snippet(string content)
        {
            const int maxLength = 120;
            var singleLine = string.Join(' ', content.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)).Trim();
            return singleLine.Length <= maxLength ? singleLine : singleLine[..maxLength].TrimEnd() + "…";
        }

        private static TaskCommentDTO ToCommentDTO(TaskComment comment, int viewerId, bool archived)
        {
            return ToCommentDTO(comment, comment.Mentions.Select(m => m.User).ToList(), comment.User, viewerId, archived);
        }

        private static TaskCommentDTO ToCommentDTO(TaskComment comment, List<AppUser> mentioned, AppUser? author, int viewerId, bool archived)
        {
            return new TaskCommentDTO
            {
                Id = comment.Id,
                User = author == null ? new TaskUserDTO { Id = comment.UserId, FullName = "Một người dùng" } : ToUserDTO(author),
                Content = comment.Content,
                CreatedAt = comment.CreatedAt,
                EditedAt = comment.EditedAt,
                Mentions = mentioned.Select(ToUserDTO).ToList(),
                CanEdit = !archived && comment.UserId == viewerId
            };
        }

        // FR-TSK-12: người xem được công việc xem danh sách người theo dõi
        public async Task<List<TaskWatcherDTO>> GetWatchersAsync(int taskId, int userId, bool isAdmin)
        {
            var task = await _taskRepository.GetByIdAsync(taskId);
            if (task == null || !await CanViewAsync(task, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.NotFound);
            }

            return task.Watchers.OrderBy(w => w.AddedAt).Select(ToWatcherDTO).ToList();
        }

        // FR-TSK-12: người xem được công việc tự theo dõi (theo dõi lại thì không đổi gì); người giao hoặc Admin thêm người khác,
        // người được thêm phải đang hoạt động và thuộc phạm vi giao việc của người thêm (BR-TSK-01)
        public async Task<(TaskWatcherDTO Watcher, bool Created)> AddWatcherAsync(int taskId, int userId, bool isAdmin, AddTaskWatcherRequestDTO request)
        {
            var task = await LoadForWriteAsync(taskId, userId, isAdmin);
            var watcherUserId = request.UserId!.Value;

            var existing = task.Watchers.FirstOrDefault(w => w.UserId == watcherUserId);
            if (watcherUserId != userId && !(IsAssigner(task, userId) || isAdmin))
            {
                throw new AppException(ErrorCodes.Forbidden);
            }
            if (existing != null)
            {
                return (ToWatcherDTO(existing), false);
            }

            // BR-GEN-03: người theo dõi mới phải tồn tại và đang hoạt động
            var watcherUser = await _taskRepository.GetUserAsync(watcherUserId);
            if (watcherUser == null || watcherUser.IsAnonymized)
            {
                throw new AppException(ErrorCodes.ValidationError, "Người theo dõi không tồn tại");
            }
            if (!watcherUser.IsActive)
            {
                throw new AppException(ErrorCodes.UserInactive, extensions: new Dictionary<string, object?> { ["userIds"] = new[] { watcherUser.Id } });
            }
            if (watcherUserId != userId)
            {
                await EnsureAssigneeInScopeAsync(userId, isAdmin, watcherUser, task.Project);
            }

            var adminOverride = IsAdminOverride(task, userId, isAdmin);
            // Chỉ gán khóa ngoại: watcherUser đọc không theo dõi nên gán làm thuộc tính điều hướng sẽ bị EF chèn thành người dùng mới
            var watcher = new TaskWatcher
            {
                TaskId = task.Id,
                UserId = watcherUserId,
                AddedAt = _timeProvider.GetUtcNow().UtcDateTime
            };
            _taskRepository.AddWatcher(watcher);
            await SaveAsync();
            await LogOverrideAsync(adminOverride, userId, task.Id, "Thêm người theo dõi công việc");

            return (new TaskWatcherDTO { UserId = watcherUserId, FullName = DisplayName(watcherUser), AddedAt = watcher.AddedAt }, true);
        }

        // FR-TSK-12: ai cũng bỏ theo dõi chính mình; chỉ người giao hoặc Admin xóa người khác. Người không theo dõi thì không đổi gì
        public async Task RemoveWatcherAsync(int taskId, int watcherUserId, int userId, bool isAdmin)
        {
            var task = await LoadForWriteAsync(taskId, userId, isAdmin);
            if (watcherUserId != userId && !(IsAssigner(task, userId) || isAdmin))
            {
                throw new AppException(ErrorCodes.Forbidden);
            }

            var watcher = await _taskRepository.GetWatcherAsync(taskId, watcherUserId);
            if (watcher == null)
            {
                return;
            }

            var adminOverride = IsAdminOverride(task, userId, isAdmin);
            _taskRepository.RemoveWatcher(watcher);
            await SaveAsync();
            await LogOverrideAsync(adminOverride, userId, task.Id, "Xóa người theo dõi công việc");
        }

        // FR-TSK-15: người giao, trưởng dự án, Admin thay toàn bộ nhãn; nhãn phải còn hiệu lực. Ghi lịch sử trường Labels (BR-TSK-09)
        public async Task<List<LabelDTO>> SetLabelsAsync(int taskId, int userId, bool isAdmin, SetTaskLabelsRequestDTO request)
        {
            var task = await LoadForWriteAsync(taskId, userId, isAdmin);
            if (!(IsAssigner(task, userId) || IsProjectLead(task, userId) || isAdmin))
            {
                throw new AppException(ErrorCodes.Forbidden);
            }

            var ids = request.LabelIds.Distinct().ToList();
            var labels = ids.Count == 0 ? new List<Label>() : await _taskRepository.GetLabelsAsync(ids);
            if (labels.Count != ids.Count)
            {
                throw new AppException(ErrorCodes.ValidationError, "Có nhãn không tồn tại hoặc đã bị xóa");
            }

            var oldNames = LabelNames(task.Labels.Select(l => l.Label));
            foreach (var removed in task.Labels.Where(l => !ids.Contains(l.LabelId)).ToList())
            {
                _taskRepository.RemoveLabel(removed);
            }
            foreach (var added in labels.Where(l => task.Labels.All(x => x.LabelId != l.Id)))
            {
                task.Labels.Add(new TaskLabel { TaskId = task.Id, LabelId = added.Id });
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            Record(task, userId, TaskHistoryField.Labels, oldNames, LabelNames(labels), null, now);
            var adminOverride = IsAdminOverride(task, userId, isAdmin);
            await SaveAsync();
            await LogOverrideAsync(adminOverride, userId, task.Id, "Gắn nhãn công việc");

            return labels.OrderBy(l => l.Name).Select(ToLabelDTO).ToList();
        }

        // Tên nhãn nối bằng dấu phẩy, sắp theo tên; null khi không có nhãn nào
        private static string? LabelNames(IEnumerable<Label> labels)
        {
            var names = labels.Select(l => l.Name).OrderBy(n => n, StringComparer.CurrentCulture).ToList();
            return names.Count == 0 ? null : string.Join(", ", names);
        }

        private static LabelDTO ToLabelDTO(Label label) => new() { Id = label.Id, Name = label.Name, Color = MeetingAndTaskManagement_API.Services.Labels.LabelColors.Normalize(label.Color) };

        private static TaskWatcherDTO ToWatcherDTO(TaskWatcher watcher)
        {
            return new TaskWatcherDTO { UserId = watcher.UserId, FullName = DisplayName(watcher.User), AddedAt = watcher.AddedAt };
        }

        // Người theo dõi nhận thông báo cùng người giao, người được giao (bảng 6.15)
        private static IEnumerable<int> WatcherIds(WorkTask task) => task.Watchers.Select(w => w.UserId);

        // FR-TSK-10: người xem được công việc xem checklist
        public async Task<List<ChecklistItemDTO>> GetChecklistAsync(int taskId, int userId, bool isAdmin)
        {
            var task = await _taskRepository.GetByIdAsync(taskId);
            if (task == null || !await CanViewAsync(task, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.NotFound);
            }

            return (await _taskRepository.GetChecklistAsync(taskId)).Select(ToChecklistItemDTO).ToList();
        }

        // FR-TSK-10, BR-TSK-11: mục mới đứng cuối danh sách
        public async Task<ChecklistItemDTO> AddChecklistItemAsync(int taskId, int userId, bool isAdmin, AddChecklistItemRequestDTO request)
        {
            var task = await LoadForChecklistAsync(taskId, userId, isAdmin);
            var checklist = await _taskRepository.GetChecklistAsync(taskId);

            var item = new ChecklistItem
            {
                Task = task,
                Content = request.Content,
                SortOrder = checklist.Count == 0 ? 1 : checklist[^1].SortOrder + 1,
                CreatedBy = userId
            };
            _taskRepository.AddChecklistItem(item);
            await SaveChecklistAsync(task, userId, isAdmin, "Thêm mục checklist");

            return ToChecklistItemDTO(item);
        }

        // FR-TSK-10: sửa nội dung, đánh dấu xong, đổi thứ tự
        public async Task<ChecklistItemDTO> UpdateChecklistItemAsync(int taskId, int itemId, int userId, bool isAdmin, UpdateChecklistItemRequestDTO request)
        {
            var task = await LoadForChecklistAsync(taskId, userId, isAdmin);
            var item = await _taskRepository.GetChecklistItemAsync(taskId, itemId) ?? throw new AppException(ErrorCodes.NotFound);

            item.Content = request.Content;
            item.IsDone = request.IsDone;
            item.SortOrder = request.SortOrder ?? item.SortOrder;
            await SaveChecklistAsync(task, userId, isAdmin, "Sửa mục checklist");

            return ToChecklistItemDTO(item);
        }

        // FR-TSK-10: xóa cứng (SRS 7.3 bảng 19)
        public async Task DeleteChecklistItemAsync(int taskId, int itemId, int userId, bool isAdmin)
        {
            var task = await LoadForChecklistAsync(taskId, userId, isAdmin);
            var item = await _taskRepository.GetChecklistItemAsync(taskId, itemId) ?? throw new AppException(ErrorCodes.NotFound);

            _taskRepository.RemoveChecklistItem(item);
            await SaveChecklistAsync(task, userId, isAdmin, "Xóa mục checklist");
        }

        // SRS 3B.3: người giao, người được giao, Admin
        private static bool CanManageChecklist(WorkTask task, int userId, bool isAdmin)
        {
            return IsAssigner(task, userId) || task.AssigneeId == userId || isAdmin;
        }

        private async Task<WorkTask> LoadForChecklistAsync(int taskId, int userId, bool isAdmin)
        {
            var task = await LoadForWriteAsync(taskId, userId, isAdmin);
            if (!CanManageChecklist(task, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.Forbidden);
            }

            return task;
        }

        private async Task SaveChecklistAsync(WorkTask task, int userId, bool isAdmin, string operation)
        {
            var adminOverride = IsAdminOverride(task, userId, isAdmin);
            await SaveAsync();
            await LogOverrideAsync(adminOverride, userId, task.Id, operation);
        }

        // FR-TSK-07: bảng theo dự án (phải xem được dự án, SRS 3B.2) hoặc "việc của tôi"; công việc Đã hủy không hiện
        public async Task<TaskBoardDTO> GetBoardAsync(int userId, bool isAdmin, int? projectId)
        {
            Project? project = null;
            if (projectId != null)
            {
                project = await _taskRepository.GetProjectAsync(projectId.Value);
                if (project == null || !(isAdmin || project.Members.Any(m => m.UserId == userId)))
                {
                    throw new AppException(ErrorCodes.NotFound);
                }
            }

            var managedIds = isAdmin ? new List<int>() : await _departmentService.GetManagedDepartmentIdsAsync(userId);
            var today = Today();
            var board = new TaskBoardDTO { ProjectId = project?.Id, ProjectName = project?.Name };
            foreach (var status in BoardColumns)
            {
                var criteria = new TaskBoardCriteria(userId, isAdmin, managedIds, projectId, status, TaskBoardDTO.MaxCardsPerColumn);
                var (items, totalItems) = await _taskRepository.GetBoardColumnAsync(criteria);
                board.Columns.Add(new TaskBoardColumnDTO
                {
                    Status = status,
                    TotalItems = totalItems,
                    Tasks = items.Select(t => ToCardDTO(t, userId, isAdmin, today)).ToList()
                });
            }

            return board;
        }

        // FR-TSK-17: người xem được công việc đổi thứ tự thẻ trong cột (SRS 3B.3). Thứ tự mới nằm giữa thẻ đứng trước và thẻ kế tiếp của cột
        public async Task<TaskGetResult> MoveAsync(int id, int userId, bool isAdmin, MoveTaskRequestDTO request)
        {
            var task = await LoadForWriteAsync(id, userId, isAdmin);

            if (request.AfterTaskId == null)
            {
                var first = await _taskRepository.GetFirstSortOrderAsync(task.Status, task.Id);
                task.SortOrder = first == null ? task.SortOrder : first.Value - 1;
            }
            else
            {
                var after = request.AfterTaskId == task.Id ? null : await _taskRepository.GetByIdAsync(request.AfterTaskId.Value);
                if (after == null || !await CanViewAsync(after, userId, isAdmin))
                {
                    throw new AppException(ErrorCodes.ValidationError, "Công việc đứng trước không hợp lệ");
                }
                if (after.Status != task.Status)
                {
                    throw new AppException(ErrorCodes.ValidationError, "Hai công việc phải ở cùng một cột");
                }

                var next = await _taskRepository.GetNextSortOrderAsync(task.Status, after.SortOrder, task.Id);
                task.SortOrder = next == null ? after.SortOrder + 1 : (after.SortOrder + next.Value) / 2;
            }

            var adminOverride = IsAdminOverride(task, userId, isAdmin);
            await SaveAsync();
            await LogOverrideAsync(adminOverride, userId, task.Id, "Đổi thứ tự công việc trên bảng Kanban");

            return await GetAsync(id, userId, isAdmin);
        }

        // FR-TSK-16: xóa mềm, chỉ người giao hoặc Admin, chỉ khi Cần làm hoặc Đã hủy
        public async Task DeleteAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion)
        {
            var task = await LoadForWriteAsync(id, userId, isAdmin);
            if (!IsAssigner(task, userId) && !isAdmin)
            {
                throw new AppException(ErrorCodes.Forbidden);
            }
            if (task.Status is not (WorkTaskStatus.Todo or WorkTaskStatus.Cancelled))
            {
                throw new AppException(ErrorCodes.TaskNotDeletable);
            }
            EnsureRowVersion(task, expectedRowVersion);

            var adminOverride = IsAdminOverride(task, userId, isAdmin);
            task.IsDeleted = true;
            await SaveAsync();
            await _activityLogService.LogAsync(ActivityActions.TaskDeleted, userId, EntityType, task.Id, $"Xóa công việc \"{task.Title}\"", adminOverride);
        }

        // Người không xem được → 404 (BR-TSK-06). Dự án đã lưu trữ chặn mọi thao tác ghi (BR-PRJ-05)
        private async Task<WorkTask> LoadForWriteAsync(int id, int userId, bool isAdmin)
        {
            var task = await _taskRepository.GetTrackedByIdAsync(id);
            if (task == null || !await CanViewAsync(task, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.NotFound);
            }
            if (task.Project is { IsArchived: true })
            {
                throw new AppException(ErrorCodes.ProjectArchived);
            }

            return task;
        }

        // Dự án của công việc khi tạo hoặc đổi dự án: người dùng phải là thành viên (hoặc Admin), dự án chưa lưu trữ (SRS 3B.2)
        private async Task<Project?> LoadProjectForWriteAsync(int? projectId, int userId, bool isAdmin)
        {
            if (projectId == null)
            {
                return null;
            }

            var project = await _taskRepository.GetProjectAsync(projectId.Value);
            if (project == null || !(isAdmin || project.Members.Any(m => m.UserId == userId)))
            {
                throw new AppException(ErrorCodes.NotFound);
            }
            if (project.IsArchived)
            {
                throw new AppException(ErrorCodes.ProjectArchived);
            }

            return project;
        }

        // BR-GEN-03: người được giao phải tồn tại và đang hoạt động
        private async Task<AppUser> LoadAssigneeAsync(int assigneeId)
        {
            var assignee = await _taskRepository.GetUserAsync(assigneeId);
            if (assignee == null || assignee.IsAnonymized)
            {
                throw new AppException(ErrorCodes.ValidationError, "Người được giao không tồn tại");
            }
            if (!assignee.IsActive)
            {
                throw new AppException(ErrorCodes.UserInactive, extensions: new Dictionary<string, object?> { ["userIds"] = new[] { assignee.Id } });
            }

            return assignee;
        }

        // BR-TSK-01. Công việc có dự án: thành viên dự án. Không có dự án: chính mình, người cùng phòng ban,
        // người thuộc phòng ban mình quản lý (trưởng phòng), Admin giao cho bất kỳ ai
        private async Task EnsureAssigneeInScopeAsync(int actorId, bool isActorAdmin, AppUser assignee, Project? project)
        {
            if (project != null)
            {
                if (!project.Members.Any(m => m.UserId == assignee.Id))
                {
                    throw new AppException(ErrorCodes.AssigneeOutOfScope);
                }
                return;
            }

            if (isActorAdmin || assignee.Id == actorId)
            {
                return;
            }

            var actor = await _taskRepository.GetUserAsync(actorId);
            if (actor?.DepartmentId != null && actor.DepartmentId == assignee.DepartmentId)
            {
                return;
            }

            var managedIds = await _departmentService.GetManagedDepartmentIdsAsync(actorId);
            if (assignee.DepartmentId != null && managedIds.Contains(assignee.DepartmentId.Value))
            {
                return;
            }

            throw new AppException(ErrorCodes.AssigneeOutOfScope);
        }

        // BR-TSK-06
        private async Task<bool> CanViewAsync(WorkTask task, int userId, bool isAdmin)
        {
            if (isAdmin || task.AssignerId == userId || task.AssigneeId == userId
                || task.Project?.Members.Any(m => m.UserId == userId) == true
                || task.Watchers.Any(w => w.UserId == userId))
            {
                return true;
            }
            if (task.MeetingId != null && await _taskRepository.IsMeetingParticipantAsync(task.MeetingId.Value, userId))
            {
                return true;
            }
            if (task.Assignee.DepartmentId != null)
            {
                var managedIds = await _departmentService.GetManagedDepartmentIdsAsync(userId);
                return managedIds.Contains(task.Assignee.DepartmentId.Value);
            }

            return false;
        }

        private enum TransitionResult
        {
            Allowed,
            Invalid,
            Forbidden
        }

        // Bảng 6.14. Trưởng dự án và Admin có quyền như người giao ở T1, T2, T4, T8, T9, T10. T5, T6 (duyệt) đi qua ReviewAsync nên
        // ở đây Review → Done và người giao đưa Review → InProgress đều bị từ chối
        private static TransitionResult EvaluateTransition(WorkTask task, WorkTaskStatus target, bool isAssignee, bool isAssignerLike)
        {
            var assigneeOrAssigner = isAssignee || isAssignerLike;
            switch (task.Status, target)
            {
                case (WorkTaskStatus.Todo, WorkTaskStatus.InProgress):
                case (WorkTaskStatus.InProgress, WorkTaskStatus.Todo):
                    return assigneeOrAssigner ? TransitionResult.Allowed : TransitionResult.Forbidden;
                case (WorkTaskStatus.InProgress, WorkTaskStatus.Review):
                    if (!task.RequireApproval)
                    {
                        return TransitionResult.Invalid;
                    }
                    return isAssignee ? TransitionResult.Allowed : TransitionResult.Forbidden;
                case (WorkTaskStatus.InProgress, WorkTaskStatus.Done):
                    if (task.RequireApproval)
                    {
                        return TransitionResult.Invalid;
                    }
                    return assigneeOrAssigner ? TransitionResult.Allowed : TransitionResult.Forbidden;
                case (WorkTaskStatus.Review, WorkTaskStatus.InProgress):
                    return isAssignee ? TransitionResult.Allowed : TransitionResult.Forbidden;
                case (WorkTaskStatus.Review, WorkTaskStatus.Done):
                    return TransitionResult.Forbidden;
                case (WorkTaskStatus.Todo or WorkTaskStatus.InProgress or WorkTaskStatus.Review, WorkTaskStatus.Cancelled):
                case (WorkTaskStatus.Done, WorkTaskStatus.InProgress):
                case (WorkTaskStatus.Cancelled, WorkTaskStatus.Todo):
                    return isAssignerLike ? TransitionResult.Allowed : TransitionResult.Forbidden;
                default:
                    return TransitionResult.Invalid;
            }
        }

        // Các trạng thái người dùng chuyển sang được từ trạng thái hiện tại (để giao diện ẩn/hiện nút)
        private static List<WorkTaskStatus> GetAllowedTransitions(WorkTask task, int userId, bool isAdmin)
        {
            if (task.Project is { IsArchived: true })
            {
                return new List<WorkTaskStatus>();
            }

            var isAssignee = task.AssigneeId == userId;
            var isAssignerLike = IsAssigner(task, userId) || IsProjectLead(task, userId) || isAdmin;
            return Enum.GetValues<WorkTaskStatus>()
                .Where(target => EvaluateTransition(task, target, isAssignee, isAssignerLike) == TransitionResult.Allowed)
                .ToList();
        }

        private static bool IsAssigner(WorkTask task, int userId) => task.AssignerId == userId;

        private static bool IsProjectLead(WorkTask task, int userId)
        {
            return task.Project?.Members.Any(m => m.UserId == userId && m.ProjectRole == ProjectRole.Lead) == true;
        }

        // BR-SYS-01: Admin không phải người giao, người được giao, người theo dõi hay thành viên dự án thì thao tác ghi là "ngoài vai trò"
        private static bool IsAdminOverride(WorkTask task, int userId, bool isAdmin)
        {
            return isAdmin
                && task.AssignerId != userId
                && task.AssigneeId != userId
                && task.Watchers.All(w => w.UserId != userId)
                && task.Project?.Members.Any(m => m.UserId == userId) != true;
        }

        // BR-SYS-01: thao tác không có mã riêng chỉ ghi nhật ký khi là Admin ngoài vai trò, mã ADMIN_OVERRIDE kèm tên thao tác
        private Task LogOverrideAsync(bool adminOverride, int userId, int taskId, string operation)
        {
            return adminOverride
                ? _activityLogService.LogAsync(ActivityActions.AdminOverride, userId, EntityType, taskId, operation, isAdminOverride: true)
                : Task.CompletedTask;
        }

        // BR-TSK-09: ghi một dòng lịch sử khi giá trị thật sự đổi; trả về true nếu có ghi
        private bool Record(WorkTask task, int userId, TaskHistoryField field, string? oldValue, string? newValue, string? note, DateTime now)
        {
            if (oldValue == newValue)
            {
                return false;
            }

            _taskRepository.AddHistory(new TaskHistory
            {
                Task = task,
                UserId = userId,
                Field = field,
                OldValue = oldValue,
                NewValue = newValue,
                Note = note,
                ChangedAt = now
            });
            return true;
        }

        // Bảng 6.15. NotificationService tự bỏ qua người thực hiện và người bị vô hiệu (BR-NTF-01)
        private Task NotifyAsync(string type, IEnumerable<int> recipientIds, int actorId, WorkTask task, string title, string message)
        {
            return _notificationService.NotifyAsync(type, recipientIds, actorId, title, message, EntityType, task.Id, $"/Tasks/Details/{task.Id}");
        }

        private Task NotifyAssignedAsync(WorkTask task, int actorId)
        {
            var dueDate = task.DueDate == null ? string.Empty : $" Hạn chót: {task.DueDate:dd/MM/yyyy}.";
            return NotifyAsync(NotificationTypes.TaskAssigned, new[] { task.AssigneeId }, actorId, task,
                $"Công việc được giao: {task.Title}",
                $"Bạn được giao công việc \"{task.Title}\".{dueDate}");
        }

        // T3 báo người giao có việc chờ duyệt; T7 (rút lại yêu cầu duyệt) không có thông báo; các chuyển còn lại báo người giao và người được giao
        private Task NotifyStatusChangedAsync(WorkTask task, int actorId, WorkTaskStatus oldStatus, string? reason)
        {
            if (oldStatus == WorkTaskStatus.InProgress && task.Status == WorkTaskStatus.Review)
            {
                return NotifyAsync(NotificationTypes.TaskReviewRequested, new[] { task.AssignerId }, actorId, task,
                    $"Công việc chờ duyệt: {task.Title}",
                    $"Công việc \"{task.Title}\" đã được gửi để bạn duyệt.");
            }
            if (oldStatus == WorkTaskStatus.Review && task.Status == WorkTaskStatus.InProgress)
            {
                return Task.CompletedTask;
            }

            var reasonText = reason == null ? string.Empty : $" Lý do: {reason}";
            return NotifyAsync(NotificationTypes.TaskStatusChanged, new[] { task.AssignerId, task.AssigneeId }.Concat(WatcherIds(task)), actorId, task,
                $"Công việc đổi trạng thái: {task.Title}",
                $"Công việc \"{task.Title}\" chuyển từ {StatusLabel(oldStatus)} sang {StatusLabel(task.Status)}.{reasonText}");
        }

        private static string StatusLabel(WorkTaskStatus status) => status switch
        {
            WorkTaskStatus.Todo => "Cần làm",
            WorkTaskStatus.InProgress => "Đang làm",
            WorkTaskStatus.Review => "Chờ duyệt",
            WorkTaskStatus.Done => "Hoàn thành",
            WorkTaskStatus.Cancelled => "Đã hủy",
            _ => status.ToString()
        };

        // BR-TSK-04
        private static void ValidateDates(SaveTaskRequestDTO request)
        {
            if (request.StartDate != null && request.DueDate != null && request.DueDate < request.StartDate)
            {
                throw new AppException(ErrorCodes.ValidationError, "Hạn chót không được trước ngày bắt đầu");
            }
        }

        // BR-TSK-08
        private static void ValidateApproval(bool requireApproval, bool assigneeIsAssigner)
        {
            if (requireApproval && assigneeIsAssigner)
            {
                throw new AppException(ErrorCodes.ValidationError, "Chỉ yêu cầu duyệt khi người được giao khác người giao");
            }
        }

        private static void EnsureRowVersion(WorkTask task, byte[] expectedRowVersion)
        {
            if (!task.RowVersion.SequenceEqual(expectedRowVersion))
            {
                throw new AppException(ErrorCodes.ConcurrencyConflict);
            }
        }

        private async Task SaveAsync()
        {
            try
            {
                await _taskRepository.SaveChangesAsync();
            }
            catch (ConcurrencyConflictException)
            {
                throw new AppException(ErrorCodes.ConcurrencyConflict);
            }
        }

        private DateOnly Today()
        {
            return DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime + VietnamOffset);
        }

        // SRS 8.1: trường sắp xếp ngoài danh sách cho phép → 400
        private static TaskSortField ParseSortField(string sortBy)
        {
            return sortBy.ToLowerInvariant() switch
            {
                "duedate" => TaskSortField.DueDate,
                "priority" => TaskSortField.Priority,
                "createdat" => TaskSortField.CreatedAt,
                "title" => TaskSortField.Title,
                _ => throw new AppException(ErrorCodes.ValidationError, "Trường sắp xếp không hợp lệ")
            };
        }

        private static bool ParseDescending(string sortDir)
        {
            return sortDir.ToLowerInvariant() switch
            {
                "asc" => false,
                "desc" => true,
                _ => throw new AppException(ErrorCodes.ValidationError, "Chiều sắp xếp phải là asc hoặc desc")
            };
        }

        private static string ToETag(byte[] rowVersion)
        {
            return $"\"{Convert.ToBase64String(rowVersion)}\"";
        }

        // BR-TSK-05
        private static bool IsOverdue(WorkTask task, DateOnly today)
        {
            return task.DueDate != null
                && task.Status is not (WorkTaskStatus.Done or WorkTaskStatus.Cancelled)
                && today > task.DueDate;
        }

        // BR-GEN-03
        private static string DisplayName(AppUser user)
        {
            if (user.IsAnonymized)
            {
                return "Người dùng đã xóa";
            }
            return user.IsActive ? user.FullName : $"{user.FullName} (đã vô hiệu)";
        }

        private static TaskUserDTO ToUserDTO(AppUser user)
        {
            return new TaskUserDTO { Id = user.Id, FullName = DisplayName(user) };
        }

        private static TaskListItemDTO ToListItemDTO(WorkTask task, DateOnly today)
        {
            return new TaskListItemDTO
            {
                ETag = ToETag(task.RowVersion),
                Id = task.Id,
                Title = task.Title,
                ProjectId = task.ProjectId,
                ProjectName = task.Project?.Name,
                Assignee = ToUserDTO(task.Assignee),
                DueDate = task.DueDate,
                Priority = task.Priority,
                Status = task.Status,
                Progress = task.Progress,
                IsOverdue = IsOverdue(task, today)
            };
        }

        private static bool CanReview(WorkTask task, int userId)
        {
            return task.Project is not { IsArchived: true } && task.Status == WorkTaskStatus.Review && IsAssigner(task, userId);
        }

        private static TaskBoardCardDTO ToCardDTO(WorkTask task, int userId, bool isAdmin, DateOnly today)
        {
            return new TaskBoardCardDTO
            {
                Id = task.Id,
                Title = task.Title,
                Assignee = ToUserDTO(task.Assignee),
                DueDate = task.DueDate,
                Priority = task.Priority,
                Progress = task.Progress,
                IsOverdue = IsOverdue(task, today),
                RequireApproval = task.RequireApproval,
                CanReview = CanReview(task, userId),
                AllowedTransitions = GetAllowedTransitions(task, userId, isAdmin),
                ETag = ToETag(task.RowVersion)
            };
        }

        private static ChecklistItemDTO ToChecklistItemDTO(ChecklistItem item)
        {
            return new ChecklistItemDTO { Id = item.Id, Content = item.Content, IsDone = item.IsDone, SortOrder = item.SortOrder };
        }

        private static TaskDTO ToDTO(WorkTask task, List<ChecklistItem> checklist, int userId, bool isAdmin, DateOnly today)
        {
            var archived = task.Project is { IsArchived: true };
            var canEdit = !archived
                && task.Status is not (WorkTaskStatus.Done or WorkTaskStatus.Cancelled)
                && (IsAssigner(task, userId) || IsProjectLead(task, userId) || isAdmin);
            var canDelete = !archived
                && (task.Status is WorkTaskStatus.Todo or WorkTaskStatus.Cancelled)
                && (IsAssigner(task, userId) || isAdmin);

            return new TaskDTO
            {
                Id = task.Id,
                Title = task.Title,
                Description = task.Description,
                ProjectId = task.ProjectId,
                ProjectName = task.Project?.Name,
                MeetingId = task.MeetingId,
                Assigner = ToUserDTO(task.Assigner),
                Assignee = ToUserDTO(task.Assignee),
                StartDate = task.StartDate,
                DueDate = task.DueDate,
                Priority = task.Priority,
                Status = task.Status,
                Progress = task.Progress,
                RequireApproval = task.RequireApproval,
                CompletedAt = task.CompletedAt,
                CancelReason = task.CancelReason,
                IsOverdue = IsOverdue(task, today),
                CreatedAt = task.CreatedAt,
                AllowedTransitions = GetAllowedTransitions(task, userId, isAdmin),
                CanEdit = canEdit,
                CanSetCompletion = !archived && task.Status != WorkTaskStatus.Cancelled
                    && (task.AssigneeId == userId || IsAssigner(task, userId) || IsProjectLead(task, userId) || isAdmin),
                CanDelete = canDelete,
                CanReview = CanReview(task, userId),
                CanUpdateProgress = !archived
                    && task.AssigneeId == userId
                    && task.Status is not (WorkTaskStatus.Done or WorkTaskStatus.Cancelled),
                Checklist = checklist.Select(ToChecklistItemDTO).ToList(),
                CanManageChecklist = !archived && CanManageChecklist(task, userId, isAdmin),
                Watchers = task.Watchers.OrderBy(w => w.AddedAt).Select(ToWatcherDTO).ToList(),
                IsWatching = task.Watchers.Any(w => w.UserId == userId),
                CanWatch = !archived,
                CanManageWatchers = !archived && (IsAssigner(task, userId) || isAdmin),
                CanComment = !archived,
                Labels = task.Labels.Where(l => l.Label != null).Select(l => ToLabelDTO(l.Label)).OrderBy(l => l.Name).ToList(),
                CanManageLabels = !archived && (IsAssigner(task, userId) || IsProjectLead(task, userId) || isAdmin)
            };
        }
    }
}
