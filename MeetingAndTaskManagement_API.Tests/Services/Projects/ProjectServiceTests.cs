using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Projects;
using MeetingAndTaskManagement_API.Services.Projects;
using MeetingAndTaskManagement_API.Tests.Services.Notifications;
using MeetingAndTaskManagement_API.Tests.Services.System;
using MeetingAndTaskManagement_Contracts.DTO.Projects;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Tests.Services.Projects
{
    public class ProjectServiceTests
    {
        private const int LeadId = 1;
        private const int MemberId = 2;
        private const int OutsiderId = 3;
        private const int InactiveId = 4;
        private const int SecondLeadId = 5;
        private const int AdminId = 9;

        private static readonly byte[] RowVersion = { 1, 0, 0, 0, 0, 0, 0, 1 };

        private static List<AppUser> NewUsers() => new()
        {
            new AppUser { Id = LeadId, FullName = "Trưởng dự án", IsActive = true },
            new AppUser { Id = MemberId, FullName = "Thành viên", IsActive = true },
            new AppUser { Id = OutsiderId, FullName = "Người ngoài", IsActive = true },
            new AppUser { Id = InactiveId, FullName = "Người đã nghỉ", IsActive = false },
            new AppUser { Id = SecondLeadId, FullName = "Trưởng dự án phụ", IsActive = true },
            new AppUser { Id = AdminId, FullName = "Quản trị", IsActive = true }
        };

        // Dự án 1: Lead + Member; dự án 2: đã lưu trữ, chỉ có Lead
        private static FakeProjectRepository NewRepository()
        {
            var users = NewUsers();
            var repository = new FakeProjectRepository(users);
            repository.Seed(NewProject(1, "Dự án A", archived: false, (LeadId, ProjectRole.Lead), (MemberId, ProjectRole.Member)));
            repository.Seed(NewProject(2, "Dự án cũ", archived: true, (LeadId, ProjectRole.Lead)));
            return repository;
        }

        private static Project NewProject(int id, string name, bool archived, params (int UserId, ProjectRole Role)[] members) => new()
        {
            Id = id,
            Name = name,
            OwnerId = LeadId,
            IsArchived = archived,
            RowVersion = RowVersion,
            Members = members.Select(m => new ProjectMember { ProjectId = id, UserId = m.UserId, ProjectRole = m.Role }).ToList()
        };

        private static ProjectService NewService(
            FakeProjectRepository repository,
            RecordingActivityLogService? activityLog = null,
            RecordingNotificationService? notifications = null) =>
            new(repository, TimeProvider.System, activityLog ?? new RecordingActivityLogService(), notifications ?? new RecordingNotificationService());

        private static SaveProjectRequestDTO Request(string name = "Dự án mới", DateOnly? start = null, DateOnly? end = null) => new()
        {
            Name = name,
            StartDate = start,
            EndDate = end
        };

        private static async Task AssertErrorAsync(string code, Func<Task> action)
        {
            var exception = await Assert.ThrowsAsync<AppException>(action);
            Assert.Equal(code, exception.Code);
        }

        [Fact]
        public async Task Create_MakesCreatorOwnerAndLead_WithPlanningStatus()
        {
            var repository = NewRepository();
            var service = NewService(repository);

            var result = await service.CreateAsync(MemberId, Request());

            Assert.Equal(ProjectStatus.Planning, result.Project.Status);
            Assert.Equal(MemberId, result.Project.OwnerId);
            var member = Assert.Single(result.Project.Members);
            Assert.Equal(MemberId, member.UserId);
            Assert.Equal(ProjectRole.Lead, member.ProjectRole);
        }

        [Fact]
        public async Task Create_EndDateBeforeStartDate_Throws()
        {
            var service = NewService(NewRepository());

            await AssertErrorAsync(ErrorCodes.ValidationError,
                () => service.CreateAsync(LeadId, Request(start: new DateOnly(2026, 10, 20), end: new DateOnly(2026, 10, 10))));
        }

        [Fact]
        public async Task Create_EndDateEqualToStartDate_IsAllowed()
        {
            var service = NewService(NewRepository());

            var result = await service.CreateAsync(LeadId, Request(start: new DateOnly(2026, 10, 20), end: new DateOnly(2026, 10, 20)));

            Assert.Equal(new DateOnly(2026, 10, 20), result.Project.EndDate);
        }

        [Fact]
        public async Task Get_ByNonMember_IsNotFound_ButAdminCanView()
        {
            var service = NewService(NewRepository());

            await AssertErrorAsync(ErrorCodes.NotFound, () => service.GetAsync(1, OutsiderId, isAdmin: false));
            var result = await service.GetAsync(1, AdminId, isAdmin: true);

            Assert.Equal("Dự án A", result.Project.Name);
            Assert.True(result.Project.CanManage);
        }

        [Fact]
        public async Task Get_MarksCanManageOnlyForLeadOrAdmin()
        {
            var service = NewService(NewRepository());

            var asLead = await service.GetAsync(1, LeadId, isAdmin: false);
            var asMember = await service.GetAsync(1, MemberId, isAdmin: false);

            Assert.True(asLead.Project.CanManage);
            Assert.False(asMember.Project.CanManage);
        }

        [Fact]
        public async Task GetList_ForNonAdmin_ShowsOnlyOwnProjects_AndHidesArchivedByDefault()
        {
            var service = NewService(NewRepository());

            var active = await service.GetListAsync(MemberId, isAdmin: false, new ProjectQueryDTO());
            var archived = await service.GetListAsync(LeadId, isAdmin: false, new ProjectQueryDTO { Archived = true });
            var outsider = await service.GetListAsync(OutsiderId, isAdmin: false, new ProjectQueryDTO());

            Assert.Equal("Dự án A", Assert.Single(active.Items).Name);
            Assert.Equal("Dự án cũ", Assert.Single(archived.Items).Name);
            Assert.Empty(outsider.Items);
        }

        [Fact]
        public async Task GetList_ForAdmin_SeesProjectsHeIsNotAMemberOf()
        {
            var service = NewService(NewRepository());

            var result = await service.GetListAsync(AdminId, isAdmin: true, new ProjectQueryDTO());

            Assert.Equal(1, result.TotalItems);
        }

        [Fact]
        public async Task GetList_UnknownSortField_Throws()
        {
            var service = NewService(NewRepository());

            await AssertErrorAsync(ErrorCodes.ValidationError,
                () => service.GetListAsync(LeadId, isAdmin: false, new ProjectQueryDTO { SortBy = "owner" }));
        }

        [Fact]
        public async Task Update_ByMemberWhoIsNotLead_IsForbidden()
        {
            var service = NewService(NewRepository());

            await AssertErrorAsync(ErrorCodes.Forbidden, () => service.UpdateAsync(1, MemberId, false, RowVersion, Request()));
        }

        [Fact]
        public async Task Update_ByNonMember_IsNotFound()
        {
            var service = NewService(NewRepository());

            await AssertErrorAsync(ErrorCodes.NotFound, () => service.UpdateAsync(1, OutsiderId, false, RowVersion, Request()));
        }

        [Fact]
        public async Task Update_ArchivedProject_IsRejected()
        {
            var service = NewService(NewRepository());

            await AssertErrorAsync(ErrorCodes.ProjectArchived, () => service.UpdateAsync(2, LeadId, false, RowVersion, Request()));
        }

        [Fact]
        public async Task Update_WithStaleRowVersion_IsConcurrencyConflict()
        {
            var service = NewService(NewRepository());

            await AssertErrorAsync(ErrorCodes.ConcurrencyConflict,
                () => service.UpdateAsync(1, LeadId, false, new byte[] { 9, 9, 9, 9, 9, 9, 9, 9 }, Request()));
        }

        [Fact]
        public async Task Update_ByLead_ChangesInformation()
        {
            var repository = NewRepository();
            var service = NewService(repository);

            var result = await service.UpdateAsync(1, LeadId, false, RowVersion, Request("Tên mới"));

            Assert.Equal("Tên mới", result.Project.Name);
            Assert.Equal(1, repository.SaveCount);
        }

        [Theory]
        [InlineData(ProjectStatus.Active)]
        [InlineData(ProjectStatus.OnHold)]
        [InlineData(ProjectStatus.Completed)]
        [InlineData(ProjectStatus.Cancelled)]
        [InlineData(ProjectStatus.Planning)]
        public async Task ChangeStatus_AllowsAnyValue(ProjectStatus status)
        {
            var service = NewService(NewRepository());

            var result = await service.ChangeStatusAsync(1, LeadId, false, RowVersion, status);

            Assert.Equal(status, result.Project.Status);
        }

        [Fact]
        public async Task ChangeStatus_OnArchivedProject_IsRejected()
        {
            var service = NewService(NewRepository());

            await AssertErrorAsync(ErrorCodes.ProjectArchived,
                () => service.ChangeStatusAsync(2, LeadId, false, RowVersion, ProjectStatus.Active));
        }

        [Fact]
        public async Task Archive_ThenUnarchive_KeepsStatusAndTogglesFlag()
        {
            var service = NewService(NewRepository());
            await service.ChangeStatusAsync(1, LeadId, false, RowVersion, ProjectStatus.OnHold);

            var archived = await service.SetArchivedAsync(1, LeadId, false, RowVersion, archived: true);
            var restored = await service.SetArchivedAsync(1, LeadId, false, RowVersion, archived: false);

            Assert.True(archived.Project.IsArchived);
            Assert.NotNull(archived.Project.ArchivedAt);
            Assert.False(restored.Project.IsArchived);
            Assert.Null(restored.Project.ArchivedAt);
            Assert.Equal(ProjectStatus.OnHold, restored.Project.Status);
        }

        [Fact]
        public async Task Archive_ByMemberWhoIsNotLead_IsForbidden()
        {
            var service = NewService(NewRepository());

            await AssertErrorAsync(ErrorCodes.Forbidden, () => service.SetArchivedAsync(1, MemberId, false, RowVersion, archived: true));
        }

        [Fact]
        public async Task AddMembers_AddsNewPeople_AndSkipsExistingOnes()
        {
            var service = NewService(NewRepository());

            var members = await service.AddMembersAsync(1, LeadId, false,
                new AddProjectMembersRequestDTO { UserIds = new List<int> { MemberId, OutsiderId }, ProjectRole = ProjectRole.Member });

            Assert.Equal(3, members.Count);
            Assert.Equal(ProjectRole.Member, members.Single(m => m.UserId == MemberId).ProjectRole);
            Assert.Contains(members, m => m.UserId == OutsiderId);
        }

        [Fact]
        public async Task AddMembers_NotifiesOnlyThePeopleActuallyAdded()
        {
            var notifications = new RecordingNotificationService();
            var service = NewService(NewRepository(), notifications: notifications);

            await service.AddMembersAsync(1, LeadId, false,
                new AddProjectMembersRequestDTO { UserIds = new List<int> { MemberId, OutsiderId }, ProjectRole = ProjectRole.Lead });

            var entry = Assert.Single(notifications.Entries);
            Assert.Equal(NotificationTypes.ProjectMemberAdded, entry.Type);
            Assert.Equal(new[] { OutsiderId }, entry.RecipientIds);
            Assert.Equal(LeadId, entry.ActorId);
            Assert.Equal("Project", entry.EntityType);
            Assert.Equal(1, entry.EntityId);
            Assert.Equal("/Projects/Details/1", entry.Link);
            Assert.Contains("Dự án A", entry.Title);
            Assert.Contains("Trưởng dự án", entry.Message);
        }

        [Fact]
        public async Task AddMembers_InactiveUser_IsRejected()
        {
            var service = NewService(NewRepository());

            await AssertErrorAsync(ErrorCodes.UserInactive,
                () => service.AddMembersAsync(1, LeadId, false, new AddProjectMembersRequestDTO { UserIds = new List<int> { InactiveId } }));
        }

        [Fact]
        public async Task AddMembers_UnknownUser_IsRejected()
        {
            var service = NewService(NewRepository());

            await AssertErrorAsync(ErrorCodes.ValidationError,
                () => service.AddMembersAsync(1, LeadId, false, new AddProjectMembersRequestDTO { UserIds = new List<int> { 999 } }));
        }

        [Fact]
        public async Task AddMembers_OnArchivedProject_IsRejected()
        {
            var service = NewService(NewRepository());

            await AssertErrorAsync(ErrorCodes.ProjectArchived,
                () => service.AddMembersAsync(2, LeadId, false, new AddProjectMembersRequestDTO { UserIds = new List<int> { MemberId } }));
        }

        [Fact]
        public async Task RemoveMember_LastActiveLead_IsRejected()
        {
            var service = NewService(NewRepository());

            await AssertErrorAsync(ErrorCodes.LastProjectLead, () => service.RemoveMemberAsync(1, LeadId, false, LeadId));
        }

        [Fact]
        public async Task RemoveMember_LeadWhenAnotherLeadExists_IsAllowed()
        {
            var service = NewService(NewRepository());
            await service.AddMembersAsync(1, LeadId, false,
                new AddProjectMembersRequestDTO { UserIds = new List<int> { SecondLeadId }, ProjectRole = ProjectRole.Lead });

            await service.RemoveMemberAsync(1, SecondLeadId, false, LeadId);

            var members = await service.GetMembersAsync(1, SecondLeadId, false);
            Assert.DoesNotContain(members, m => m.UserId == LeadId);
        }

        [Fact]
        public async Task RemoveMember_NotInProject_IsNotFound()
        {
            var service = NewService(NewRepository());

            await AssertErrorAsync(ErrorCodes.NotFound, () => service.RemoveMemberAsync(1, LeadId, false, OutsiderId));
        }

        [Fact]
        public async Task ChangeMemberRole_DemotingLastActiveLead_IsRejected()
        {
            var service = NewService(NewRepository());

            await AssertErrorAsync(ErrorCodes.LastProjectLead,
                () => service.ChangeMemberRoleAsync(1, LeadId, false, LeadId, ProjectRole.Member));
        }

        [Fact]
        public async Task ChangeMemberRole_PromotingMemberToLead_Works()
        {
            var service = NewService(NewRepository());

            var members = await service.ChangeMemberRoleAsync(1, LeadId, false, MemberId, ProjectRole.Lead);

            Assert.Equal(ProjectRole.Lead, members.Single(m => m.UserId == MemberId).ProjectRole);
        }

        [Fact]
        public async Task GetMembers_PutsLeadsFirst_AndMarksInactiveUsers()
        {
            var repository = NewRepository();
            var service = NewService(repository);
            repository.Seed(NewProject(3, "Có người nghỉ", archived: false, (MemberId, ProjectRole.Member), (LeadId, ProjectRole.Lead), (InactiveId, ProjectRole.Member)));

            var members = await service.GetMembersAsync(3, LeadId, false);

            Assert.Equal(LeadId, members[0].UserId);
            Assert.Equal("Người đã nghỉ (đã vô hiệu)", members.Single(m => m.UserId == InactiveId).FullName);
        }

        [Fact]
        public async Task Create_WritesActivityLog()
        {
            var activityLog = new RecordingActivityLogService();
            var service = NewService(NewRepository(), activityLog);

            var result = await service.CreateAsync(MemberId, Request());

            var entry = Assert.Single(activityLog.Entries);
            Assert.Equal(ActivityActions.ProjectCreated, entry.Action);
            Assert.Equal(MemberId, entry.UserId);
            Assert.Equal(result.Project.Id, entry.EntityId);
            Assert.False(entry.IsAdminOverride);
        }

        [Fact]
        public async Task ChangeStatus_ByLead_LogsStatusChangeWithoutOverrideFlag()
        {
            var activityLog = new RecordingActivityLogService();
            var service = NewService(NewRepository(), activityLog);

            await service.ChangeStatusAsync(1, LeadId, false, RowVersion, ProjectStatus.Active);

            var entry = Assert.Single(activityLog.Entries);
            Assert.Equal(ActivityActions.ProjectStatusChanged, entry.Action);
            Assert.False(entry.IsAdminOverride);
        }

        [Fact]
        public async Task ChangeStatus_ByAdminWhoIsNotMember_FlagsAdminOverride()
        {
            var activityLog = new RecordingActivityLogService();
            var service = NewService(NewRepository(), activityLog);

            await service.ChangeStatusAsync(1, AdminId, true, RowVersion, ProjectStatus.Active);

            var entry = Assert.Single(activityLog.Entries);
            Assert.Equal(ActivityActions.ProjectStatusChanged, entry.Action);
            Assert.True(entry.IsAdminOverride);
        }

        [Fact]
        public async Task Update_ByLead_WritesNoLog_ButByOutsideAdmin_WritesAdminOverride()
        {
            var activityLog = new RecordingActivityLogService();
            var service = NewService(NewRepository(), activityLog);

            await service.UpdateAsync(1, LeadId, false, RowVersion, Request("Tên mới"));
            Assert.Empty(activityLog.Entries);

            await service.UpdateAsync(1, AdminId, true, RowVersion, Request("Tên khác"));
            var entry = Assert.Single(activityLog.Entries);
            Assert.Equal(ActivityActions.AdminOverride, entry.Action);
            Assert.True(entry.IsAdminOverride);
        }

        [Fact]
        public async Task Archive_ThenUnarchive_WritesMatchingLogs()
        {
            var activityLog = new RecordingActivityLogService();
            var service = NewService(NewRepository(), activityLog);

            await service.SetArchivedAsync(1, LeadId, false, RowVersion, archived: true);
            await service.SetArchivedAsync(1, LeadId, false, RowVersion, archived: false);

            Assert.Equal(new[] { ActivityActions.ProjectArchived, ActivityActions.ProjectUnarchived }, activityLog.Entries.Select(e => e.Action));
        }

        [Fact]
        public async Task Archive_WhenAlreadyArchived_WritesNoLog()
        {
            var activityLog = new RecordingActivityLogService();
            var service = NewService(NewRepository(), activityLog);

            await service.SetArchivedAsync(2, LeadId, false, RowVersion, archived: true);

            Assert.Empty(activityLog.Entries);
        }

        [Fact]
        public async Task AddMembers_ByOutsideAdmin_WritesAdminOverride()
        {
            var activityLog = new RecordingActivityLogService();
            var service = NewService(NewRepository(), activityLog);

            await service.AddMembersAsync(1, AdminId, true, new AddProjectMembersRequestDTO { UserIds = new List<int> { OutsiderId } });

            Assert.Equal(ActivityActions.AdminOverride, Assert.Single(activityLog.Entries).Action);
        }

        [Fact]
        public async Task RemoveMember_WithOpenTasks_IsRejected_ButAllowedOnceTheyAreClosed()
        {
            var repository = NewRepository();
            repository.OpenTaskAssignments.Add((1, MemberId));
            var service = NewService(repository);

            await AssertErrorAsync(ErrorCodes.MemberHasOpenTasks, () => service.RemoveMemberAsync(1, LeadId, false, MemberId));
            repository.OpenTaskAssignments.Clear();
            await service.RemoveMemberAsync(1, LeadId, false, MemberId);

            var members = await service.GetMembersAsync(1, LeadId, false);
            Assert.DoesNotContain(members, m => m.UserId == MemberId);
        }

        [Fact]
        public async Task GetProgress_CountsEveryStatus_AndIgnoresCancelledInThePercentage()
        {
            var repository = NewRepository();
            repository.TaskCounts[1] = new Dictionary<WorkTaskStatus, int>
            {
                [WorkTaskStatus.Done] = 2,
                [WorkTaskStatus.InProgress] = 1,
                [WorkTaskStatus.Todo] = 2,
                [WorkTaskStatus.Cancelled] = 3
            };
            var service = NewService(repository);

            var progress = await service.GetProgressAsync(1, MemberId, false);

            Assert.Equal(8, progress.TotalTasks);
            Assert.Equal(0, progress.CountsByStatus[WorkTaskStatus.Review]);
            Assert.Equal(40, progress.PercentComplete);
        }

        [Fact]
        public async Task GetProgress_RoundsToWholeNumber_AndIsZeroWithoutTasks()
        {
            var repository = NewRepository();
            repository.TaskCounts[1] = new Dictionary<WorkTaskStatus, int> { [WorkTaskStatus.Done] = 1, [WorkTaskStatus.Todo] = 2 };
            repository.TaskCounts[2] = new Dictionary<WorkTaskStatus, int> { [WorkTaskStatus.Cancelled] = 4 };
            var service = NewService(repository);

            Assert.Equal(33, (await service.GetProgressAsync(1, LeadId, false)).PercentComplete);
            Assert.Equal(0, (await service.GetProgressAsync(2, LeadId, false)).PercentComplete);
        }

        [Fact]
        public async Task GetProgress_ByNonMember_IsNotFound_ButAdminCanView()
        {
            var service = NewService(NewRepository());

            await AssertErrorAsync(ErrorCodes.NotFound, () => service.GetProgressAsync(1, OutsiderId, false));
            var progress = await service.GetProgressAsync(1, AdminId, true);

            Assert.Equal(0, progress.TotalTasks);
        }

        private class FakeProjectRepository : IProjectRepository
        {
            private readonly List<AppUser> _users;
            private readonly List<Project> _projects = new();

            public FakeProjectRepository(List<AppUser> users)
            {
                _users = users;
            }

            public int SaveCount { get; private set; }

            public void Seed(Project project)
            {
                Link(project);
                _projects.Add(project);
            }

            public Task<(List<ProjectListRow> Items, int TotalItems)> SearchAsync(ProjectSearchCriteria criteria)
            {
                var query = _projects.Where(p => p.IsArchived == criteria.Archived);
                if (!criteria.IsAdmin)
                {
                    query = query.Where(p => p.Members.Any(m => m.UserId == criteria.UserId));
                }
                if (criteria.Status != null)
                {
                    query = query.Where(p => p.Status == criteria.Status);
                }
                if (!string.IsNullOrWhiteSpace(criteria.Keyword))
                {
                    query = query.Where(p => p.Name.Contains(criteria.Keyword, StringComparison.CurrentCultureIgnoreCase));
                }

                var filtered = query.OrderBy(p => p.Name).ToList();
                var items = filtered
                    .Skip((criteria.Page - 1) * criteria.PageSize)
                    .Take(criteria.PageSize)
                    .Select(p => new ProjectListRow(p, p.Members.Count))
                    .ToList();
                return Task.FromResult((items, filtered.Count));
            }

            public Task<Project?> GetByIdAsync(int id)
            {
                return Task.FromResult(_projects.FirstOrDefault(p => p.Id == id));
            }

            public Task<Project?> GetTrackedByIdAsync(int id)
            {
                return GetByIdAsync(id);
            }

            public Task<List<AppUser>> GetUsersByIdsAsync(IReadOnlyCollection<int> ids)
            {
                return Task.FromResult(_users.Where(u => ids.Contains(u.Id)).ToList());
            }

            public HashSet<(int ProjectId, int UserId)> OpenTaskAssignments { get; } = new();
            public Dictionary<int, Dictionary<WorkTaskStatus, int>> TaskCounts { get; } = new();

            public Task<bool> HasOpenTasksAssignedToAsync(int projectId, int userId)
            {
                return Task.FromResult(OpenTaskAssignments.Contains((projectId, userId)));
            }

            public Task<Dictionary<WorkTaskStatus, int>> CountTasksByStatusAsync(int projectId)
            {
                return Task.FromResult(TaskCounts.GetValueOrDefault(projectId) ?? new Dictionary<WorkTaskStatus, int>());
            }

            public void Add(Project project)
            {
                project.Id = _projects.Count == 0 ? 1 : _projects.Max(p => p.Id) + 1;
                project.RowVersion = RowVersion;
                _projects.Add(project);
            }

            public void RemoveMember(ProjectMember member)
            {
                member.Project.Members.Remove(member);
            }

            // Giống EF: lưu xong thì các khóa ngoại và thuộc tính điều hướng được nối lại
            public Task SaveChangesAsync()
            {
                SaveCount++;
                foreach (var project in _projects)
                {
                    Link(project);
                }
                return Task.CompletedTask;
            }

            private void Link(Project project)
            {
                project.Owner = _users.First(u => u.Id == project.OwnerId);
                foreach (var member in project.Members)
                {
                    member.ProjectId = project.Id;
                    member.Project = project;
                    member.User = _users.First(u => u.Id == member.UserId);
                }
            }
        }
    }
}
