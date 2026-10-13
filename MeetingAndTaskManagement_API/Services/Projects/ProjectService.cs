using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Meetings;
using MeetingAndTaskManagement_API.Repositories.Projects;
using MeetingAndTaskManagement_API.Services.Notifications;
using MeetingAndTaskManagement_API.Services.System;
using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Projects;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Projects
{
    public class ProjectService : IProjectService
    {
        private const string EntityType = "Project";

        private readonly IProjectRepository _projectRepository;
        private readonly TimeProvider _timeProvider;
        private readonly IActivityLogService _activityLogService;
        private readonly INotificationService _notificationService;

        public ProjectService(
            IProjectRepository projectRepository,
            TimeProvider timeProvider,
            IActivityLogService activityLogService,
            INotificationService notificationService)
        {
            _projectRepository = projectRepository;
            _timeProvider = timeProvider;
            _activityLogService = activityLogService;
            _notificationService = notificationService;
        }

        // FR-PRJ-05: mặc định ẩn dự án đã lưu trữ; Admin thấy tất cả, người khác chỉ thấy dự án mình là thành viên
        public async Task<PagedResultDTO<ProjectListItemDTO>> GetListAsync(int userId, bool isAdmin, ProjectQueryDTO query)
        {
            var page = query.Page < 1 ? 1 : query.Page;
            var pageSize = query.PageSize < 1 ? ProjectQueryDTO.DefaultPageSize : Math.Min(query.PageSize, ProjectQueryDTO.MaxPageSize);

            var criteria = new ProjectSearchCriteria(
                userId,
                isAdmin,
                query.Status,
                query.Archived,
                query.Keyword,
                ParseSortField(query.SortBy),
                ParseDescending(query.SortDir),
                page,
                pageSize);

            var (items, totalItems) = await _projectRepository.SearchAsync(criteria);
            return new PagedResultDTO<ProjectListItemDTO>
            {
                Items = items.Select(row => new ProjectListItemDTO
                {
                    Id = row.Project.Id,
                    Name = row.Project.Name,
                    StartDate = row.Project.StartDate,
                    EndDate = row.Project.EndDate,
                    Status = row.Project.Status,
                    IsArchived = row.Project.IsArchived,
                    MemberCount = row.MemberCount
                }).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                TotalPages = (int)Math.Ceiling(totalItems / (double)pageSize)
            };
        }

        // Không xem được thì 404 (SRS 3B.2)
        public async Task<ProjectGetResult> GetAsync(int id, int userId, bool isAdmin)
        {
            var project = await _projectRepository.GetByIdAsync(id);
            if (project == null || !CanView(project, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.NotFound);
            }

            return new ProjectGetResult(ToDTO(project, userId, isAdmin), ToETag(project.RowVersion));
        }

        // FR-PRJ-01, BR-PRJ-01: người tạo là chủ sở hữu và trưởng dự án. Quyền tạo (Manager, Admin) kiểm ở Controller.
        public async Task<ProjectGetResult> CreateAsync(int userId, SaveProjectRequestDTO request)
        {
            ValidateDates(request);

            var project = new Project
            {
                Name = request.Name,
                Description = request.Description,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                Status = ProjectStatus.Planning,
                OwnerId = userId,
                Members = new List<ProjectMember>
                {
                    new() { UserId = userId, ProjectRole = ProjectRole.Lead, JoinedAt = Now() }
                }
            };
            _projectRepository.Add(project);
            await SaveAsync();
            await _activityLogService.LogAsync(ActivityActions.ProjectCreated, userId, EntityType, project.Id, $"Tạo dự án \"{project.Name}\"");

            return await GetAsync(project.Id, userId, isAdmin: true);
        }

        // FR-PRJ-02, BR-PRJ-05
        public async Task<ProjectGetResult> UpdateAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, SaveProjectRequestDTO request)
        {
            var project = await LoadForManageAsync(id, userId, isAdmin);
            EnsureRowVersion(project, expectedRowVersion);
            ValidateDates(request);
            var adminOverride = IsAdminOverride(project, userId, isAdmin);

            project.Name = request.Name;
            project.Description = request.Description;
            project.StartDate = request.StartDate;
            project.EndDate = request.EndDate;
            await SaveAsync();
            await LogOverrideAsync(adminOverride, userId, project.Id, "Sửa thông tin dự án");

            return await GetAsync(id, userId, isAdmin);
        }

        // FR-PRJ-03, BR-PRJ-02: chọn tự do giữa các trạng thái
        public async Task<ProjectGetResult> ChangeStatusAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, ProjectStatus status)
        {
            var project = await LoadForManageAsync(id, userId, isAdmin);
            EnsureRowVersion(project, expectedRowVersion);

            var adminOverride = IsAdminOverride(project, userId, isAdmin);
            var oldStatus = project.Status;
            project.Status = status;
            await SaveAsync();
            await _activityLogService.LogAsync(ActivityActions.ProjectStatusChanged, userId, EntityType, project.Id, $"Đổi trạng thái từ {oldStatus} sang {status}", adminOverride);

            return await GetAsync(id, userId, isAdmin);
        }

        // FR-PRJ-07, BR-PRJ-05: lưu trữ độc lập với trạng thái, áp dụng ở mọi trạng thái
        public async Task<ProjectGetResult> SetArchivedAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, bool archived)
        {
            var project = await LoadForManageAsync(id, userId, isAdmin, allowArchived: true);
            EnsureRowVersion(project, expectedRowVersion);

            if (project.IsArchived != archived)
            {
                var adminOverride = IsAdminOverride(project, userId, isAdmin);
                project.IsArchived = archived;
                project.ArchivedAt = archived ? Now() : null;
                await SaveAsync();
                await _activityLogService.LogAsync(archived ? ActivityActions.ProjectArchived : ActivityActions.ProjectUnarchived, userId, EntityType, project.Id, archived ? $"Lưu trữ dự án \"{project.Name}\"" : $"Bỏ lưu trữ dự án \"{project.Name}\"", adminOverride);
            }

            return await GetAsync(id, userId, isAdmin);
        }

        // FR-PRJ-06, BR-PRJ-04: thành viên và Admin xem được
        public async Task<ProjectProgressDTO> GetProgressAsync(int id, int userId, bool isAdmin)
        {
            var project = await _projectRepository.GetByIdAsync(id);
            if (project == null || !CanView(project, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.NotFound);
            }

            var counts = await _projectRepository.CountTasksByStatusAsync(id);
            var countsByStatus = Enum.GetValues<WorkTaskStatus>().ToDictionary(status => status, status => counts.GetValueOrDefault(status));
            var total = countsByStatus.Values.Sum();
            var denominator = total - countsByStatus[WorkTaskStatus.Cancelled];
            return new ProjectProgressDTO
            {
                TotalTasks = total,
                CountsByStatus = countsByStatus,
                PercentComplete = denominator == 0 ? 0 : (int)Math.Round(countsByStatus[WorkTaskStatus.Done] * 100.0 / denominator, MidpointRounding.AwayFromZero)
            };
        }

        // FR-PRJ-04: thành viên và Admin xem được danh sách
        public async Task<List<ProjectMemberDTO>> GetMembersAsync(int id, int userId, bool isAdmin)
        {
            var project = await _projectRepository.GetByIdAsync(id);
            if (project == null || !CanView(project, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.NotFound);
            }

            return ToMemberDTOs(project);
        }

        // FR-PRJ-04, BR-GEN-03: người đã là thành viên được bỏ qua; người bị vô hiệu không thêm được.
        // Người mới được thêm nhận PROJECT_MEMBER_ADDED (bảng 6.15)
        public async Task<List<ProjectMemberDTO>> AddMembersAsync(int id, int userId, bool isAdmin, AddProjectMembersRequestDTO request)
        {
            var project = await LoadForManageAsync(id, userId, isAdmin);
            var adminOverride = IsAdminOverride(project, userId, isAdmin);

            var requestedIds = request.UserIds.Distinct().ToList();
            var users = (await _projectRepository.GetUsersByIdsAsync(requestedIds)).ToDictionary(u => u.Id);
            if (requestedIds.Any(requestedId => !users.ContainsKey(requestedId)))
            {
                throw new AppException(ErrorCodes.ValidationError, "Người dùng không tồn tại");
            }
            var inactiveIds = users.Values.Where(u => !u.IsActive).Select(u => u.Id).OrderBy(inactiveId => inactiveId).ToArray();
            if (inactiveIds.Length > 0)
            {
                throw new AppException(ErrorCodes.UserInactive, extensions: new Dictionary<string, object?> { ["userIds"] = inactiveIds });
            }

            var currentIds = project.Members.Select(m => m.UserId).ToHashSet();
            var addedIds = requestedIds.Where(requestedId => !currentIds.Contains(requestedId)).ToList();
            var now = Now();
            foreach (var newId in addedIds)
            {
                project.Members.Add(new ProjectMember
                {
                    ProjectId = project.Id,
                    UserId = newId,
                    ProjectRole = request.ProjectRole,
                    JoinedAt = now
                });
            }
            await SaveAsync();
            await LogOverrideAsync(adminOverride, userId, project.Id, "Thêm thành viên dự án");

            var roleName = request.ProjectRole == ProjectRole.Lead ? "Trưởng dự án" : "Thành viên";
            await _notificationService.NotifyAsync(NotificationTypes.ProjectMemberAdded, addedIds, userId,
                $"Bạn được thêm vào dự án: {project.Name}",
                $"Bạn được thêm vào dự án \"{project.Name}\" với vai trò {roleName}.",
                EntityType, project.Id, $"/Projects/Details/{project.Id}");

            return await GetMembersAsync(id, userId, isAdmin);
        }

        // FR-PRJ-04, BR-PRJ-03
        public async Task<List<ProjectMemberDTO>> ChangeMemberRoleAsync(int id, int userId, bool isAdmin, int memberUserId, ProjectRole role)
        {
            var project = await LoadForManageAsync(id, userId, isAdmin);
            var adminOverride = IsAdminOverride(project, userId, isAdmin);
            var member = project.Members.FirstOrDefault(m => m.UserId == memberUserId)
                ?? throw new AppException(ErrorCodes.NotFound);

            if (member.ProjectRole != role)
            {
                if (role == ProjectRole.Lead)
                {
                    if (!member.User.IsActive)
                    {
                        throw new AppException(ErrorCodes.UserInactive, extensions: new Dictionary<string, object?> { ["userIds"] = new[] { member.UserId } });
                    }
                }
                else
                {
                    EnsureAnotherActiveLead(project, member);
                }

                member.ProjectRole = role;
                await SaveAsync();
                await LogOverrideAsync(adminOverride, userId, project.Id, "Đổi vai trò thành viên dự án");
            }

            return await GetMembersAsync(id, userId, isAdmin);
        }

        // FR-PRJ-04, BR-PRJ-03: không xóa trưởng dự án cuối cùng, không xóa thành viên còn công việc mở
        public async Task RemoveMemberAsync(int id, int userId, bool isAdmin, int memberUserId)
        {
            var project = await LoadForManageAsync(id, userId, isAdmin);
            var adminOverride = IsAdminOverride(project, userId, isAdmin);
            var member = project.Members.FirstOrDefault(m => m.UserId == memberUserId)
                ?? throw new AppException(ErrorCodes.NotFound);

            EnsureAnotherActiveLead(project, member);
            if (await _projectRepository.HasOpenTasksAssignedToAsync(id, memberUserId))
            {
                throw new AppException(ErrorCodes.MemberHasOpenTasks);
            }

            _projectRepository.RemoveMember(member);
            await SaveAsync();
            await LogOverrideAsync(adminOverride, userId, project.Id, "Xóa thành viên dự án");
        }

        // Người không xem được → 404; xem được nhưng không phải trưởng dự án hoặc Admin → 403 (SRS 3B.2).
        // BR-PRJ-05: dự án đã lưu trữ chỉ xem, trừ thao tác bỏ lưu trữ (allowArchived)
        private async Task<Project> LoadForManageAsync(int id, int userId, bool isAdmin, bool allowArchived = false)
        {
            var project = await _projectRepository.GetTrackedByIdAsync(id);
            if (project == null || !CanView(project, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.NotFound);
            }
            if (!CanManage(project, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.Forbidden);
            }
            if (project.IsArchived && !allowArchived)
            {
                throw new AppException(ErrorCodes.ProjectArchived);
            }

            return project;
        }

        // BR-SYS-01: Admin không phải thành viên của dự án thì mọi thao tác ghi là "ngoài vai trò"
        private static bool IsAdminOverride(Project project, int userId, bool isAdmin)
        {
            return isAdmin && project.Members.All(m => m.UserId != userId);
        }

        // BR-SYS-01: thao tác không có mã riêng chỉ ghi nhật ký khi là Admin ngoài vai trò, mã ADMIN_OVERRIDE kèm tên thao tác
        private Task LogOverrideAsync(bool adminOverride, int userId, int projectId, string operation)
        {
            return adminOverride
                ? _activityLogService.LogAsync(ActivityActions.AdminOverride, userId, EntityType, projectId, operation, isAdminOverride: true)
                : Task.CompletedTask;
        }

        // BR-PRJ-03: dự án luôn có ít nhất một trưởng dự án đang hoạt động
        private static void EnsureAnotherActiveLead(Project project, ProjectMember member)
        {
            if (member.ProjectRole != ProjectRole.Lead || !member.User.IsActive)
            {
                return;
            }

            var hasAnotherActiveLead = project.Members.Any(m => m.UserId != member.UserId && m.ProjectRole == ProjectRole.Lead && m.User.IsActive);
            if (!hasAnotherActiveLead)
            {
                throw new AppException(ErrorCodes.LastProjectLead);
            }
        }

        // BR-PRJ-01
        private static void ValidateDates(SaveProjectRequestDTO request)
        {
            if (request.StartDate != null && request.EndDate != null && request.EndDate < request.StartDate)
            {
                throw new AppException(ErrorCodes.ValidationError, "Ngày kết thúc không được trước ngày bắt đầu");
            }
        }

        private static bool CanView(Project project, int userId, bool isAdmin)
        {
            return isAdmin || project.Members.Any(m => m.UserId == userId);
        }

        private static bool CanManage(Project project, int userId, bool isAdmin)
        {
            return isAdmin || project.Members.Any(m => m.UserId == userId && m.ProjectRole == ProjectRole.Lead);
        }

        private static void EnsureRowVersion(Project project, byte[] expectedRowVersion)
        {
            if (!project.RowVersion.SequenceEqual(expectedRowVersion))
            {
                throw new AppException(ErrorCodes.ConcurrencyConflict);
            }
        }

        private async Task SaveAsync()
        {
            try
            {
                await _projectRepository.SaveChangesAsync();
            }
            catch (ConcurrencyConflictException)
            {
                throw new AppException(ErrorCodes.ConcurrencyConflict);
            }
        }

        // SRS 8.1: trường sắp xếp ngoài danh sách cho phép → 400
        private static ProjectSortField ParseSortField(string sortBy)
        {
            return sortBy.ToLowerInvariant() switch
            {
                "name" => ProjectSortField.Name,
                "startdate" => ProjectSortField.StartDate,
                "enddate" => ProjectSortField.EndDate,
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

        private DateTime Now() => _timeProvider.GetUtcNow().UtcDateTime;

        private static string ToETag(byte[] rowVersion)
        {
            return $"\"{Convert.ToBase64String(rowVersion)}\"";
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

        private static List<ProjectMemberDTO> ToMemberDTOs(Project project)
        {
            return project.Members
                .OrderByDescending(m => m.ProjectRole == ProjectRole.Lead)
                .ThenBy(m => m.User.FullName)
                .ThenBy(m => m.UserId)
                .Select(m => new ProjectMemberDTO
                {
                    UserId = m.UserId,
                    FullName = DisplayName(m.User),
                    ProjectRole = m.ProjectRole,
                    JoinedAt = m.JoinedAt
                })
                .ToList();
        }

        private static ProjectDTO ToDTO(Project project, int userId, bool isAdmin)
        {
            return new ProjectDTO
            {
                Id = project.Id,
                Name = project.Name,
                Description = project.Description,
                StartDate = project.StartDate,
                EndDate = project.EndDate,
                Status = project.Status,
                IsArchived = project.IsArchived,
                ArchivedAt = project.ArchivedAt,
                OwnerId = project.OwnerId,
                OwnerName = DisplayName(project.Owner),
                CanManage = CanManage(project, userId, isAdmin),
                Members = ToMemberDTOs(project)
            };
        }
    }
}
