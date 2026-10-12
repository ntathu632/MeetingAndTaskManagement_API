using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Tasks;
using MeetingAndTaskManagement_API.Services.Tasks;
using MeetingAndTaskManagement_API.Services.Users;
using MeetingAndTaskManagement_API.Tests.Services.System;
using MeetingAndTaskManagement_Contracts.DTO.Tasks;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Tests.Services.Tasks
{
    public class TaskServiceTests
    {
        private const int AssignerId = 1;
        private const int AssigneeId = 2;
        private const int OtherDepartmentId = 3;
        private const int InactiveId = 4;
        private const int DepartmentHeadId = 6;
        private const int ProjectLeadId = 7;
        private const int ProjectMemberId = 8;
        private const int AdminId = 9;
        private const int ParticipantId = 10;

        private const int KitchenDepartment = 10;
        private const int SalesDepartment = 20;

        private static readonly byte[] RowVersion = { 1, 0, 0, 0, 0, 0, 0, 1 };
        // 12/10/2026 03:00 UTC = 10:00 giờ Việt Nam
        private static readonly DateTimeOffset Now = new(2026, 10, 12, 3, 0, 0, TimeSpan.Zero);

        private static List<AppUser> NewUsers() => new()
        {
            new AppUser { Id = AssignerId, FullName = "Người giao", IsActive = true, DepartmentId = KitchenDepartment },
            new AppUser { Id = AssigneeId, FullName = "Người được giao", IsActive = true, DepartmentId = KitchenDepartment },
            new AppUser { Id = OtherDepartmentId, FullName = "Phòng khác", IsActive = true, DepartmentId = SalesDepartment },
            new AppUser { Id = InactiveId, FullName = "Đã nghỉ", IsActive = false, DepartmentId = KitchenDepartment },
            new AppUser { Id = DepartmentHeadId, FullName = "Trưởng phòng khác", IsActive = true, DepartmentId = 30 },
            new AppUser { Id = ProjectLeadId, FullName = "Trưởng dự án", IsActive = true, DepartmentId = 40 },
            new AppUser { Id = ProjectMemberId, FullName = "Thành viên dự án", IsActive = true, DepartmentId = 40 },
            new AppUser { Id = AdminId, FullName = "Quản trị", IsActive = true },
            new AppUser { Id = ParticipantId, FullName = "Người dự họp", IsActive = true, DepartmentId = 50 }
        };

        // Dự án 1: trưởng dự án, thành viên, và người được giao; dự án 2 đã lưu trữ
        private static List<Project> NewProjects() => new()
        {
            new Project
            {
                Id = 1, Name = "Dự án A", OwnerId = ProjectLeadId, RowVersion = RowVersion,
                Members = new List<ProjectMember>
                {
                    new() { ProjectId = 1, UserId = ProjectLeadId, ProjectRole = ProjectRole.Lead },
                    new() { ProjectId = 1, UserId = ProjectMemberId, ProjectRole = ProjectRole.Member },
                    new() { ProjectId = 1, UserId = AssigneeId, ProjectRole = ProjectRole.Member }
                }
            },
            new Project
            {
                Id = 2, Name = "Dự án cũ", OwnerId = ProjectLeadId, IsArchived = true, RowVersion = RowVersion,
                Members = new List<ProjectMember>
                {
                    new() { ProjectId = 2, UserId = ProjectLeadId, ProjectRole = ProjectRole.Lead },
                    new() { ProjectId = 2, UserId = AssigneeId, ProjectRole = ProjectRole.Member }
                }
            }
        };

        private static WorkTask NewTask(int id, WorkTaskStatus status = WorkTaskStatus.Todo, int? projectId = null, bool requireApproval = false, int assigneeId = AssigneeId) => new()
        {
            Id = id,
            Title = $"Công việc {id}",
            AssignerId = AssignerId,
            AssigneeId = assigneeId,
            ProjectId = projectId,
            Status = status,
            RequireApproval = requireApproval,
            Priority = TaskPriority.Medium,
            RowVersion = RowVersion
        };

        [Theory]
        [InlineData(WorkTaskStatus.Todo)]
        [InlineData(WorkTaskStatus.InProgress)]
        [InlineData(WorkTaskStatus.Review)]
        public async Task Completion_AssigneeCanFinishWithoutApprovalAndReopen(WorkTaskStatus status)
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, status, requireApproval: true));
            var done = await context.Service.SetCompletionAsync(1, AssigneeId, false, RowVersion, true);
            Assert.Equal(WorkTaskStatus.Done, done.Task.Status);
            Assert.False(done.Task.RequireApproval);
            Assert.NotNull(done.Task.CompletedAt);
            var reopened = await context.Service.SetCompletionAsync(1, AssigneeId, false, RowVersion, false);
            Assert.Equal(WorkTaskStatus.Todo, reopened.Task.Status);
            Assert.Null(reopened.Task.CompletedAt);
        }

        [Fact]
        public async Task Completion_RejectsReadOnlyMemberAndStaleVersion()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, projectId: 1));
            await AssertErrorAsync(ErrorCodes.Forbidden, () => context.Service.SetCompletionAsync(1, ProjectMemberId, false, RowVersion, true));
            await AssertErrorAsync(ErrorCodes.ConcurrencyConflict, () => context.Service.SetCompletionAsync(1, AssigneeId, false, new byte[] { 99 }, true));
        }

        [Fact]
        public async Task Completion_RejectsCancelledAndArchivedTasks()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, WorkTaskStatus.Cancelled), NewTask(2, projectId: 2));
            await AssertErrorAsync(ErrorCodes.TaskClosed, () => context.Service.SetCompletionAsync(1, AssigneeId, false, RowVersion, true));
            await AssertErrorAsync(ErrorCodes.ProjectArchived, () => context.Service.SetCompletionAsync(2, AssigneeId, false, RowVersion, true));
        }

        private class Context
        {
            public FakeTaskRepository Repository { get; } = new(NewUsers(), NewProjects());
            public RecordingActivityLogService ActivityLog { get; } = new();
            public FakeDepartmentService Departments { get; } = new();

            public Context()
            {
                // Trưởng phòng ban Kinh doanh (id 20) là người dùng DepartmentHeadId
                Departments.Managed[DepartmentHeadId] = new List<int> { SalesDepartment };
            }

            public Notifications.RecordingNotificationService Notifications { get; } = new();

            public TaskService Service => new(Repository, Departments, ActivityLog, Notifications, new FixedTimeProvider(Now));
        }

        private static SaveTaskRequestDTO Request(int assigneeId = AssigneeId, int? projectId = null, string title = "Soạn kế hoạch", bool requireApproval = false) => new()
        {
            Title = title,
            AssigneeId = assigneeId,
            ProjectId = projectId,
            RequireApproval = requireApproval
        };

        private static async Task AssertErrorAsync(string code, Func<Task> action)
        {
            var exception = await Assert.ThrowsAsync<AppException>(action);
            Assert.Equal(code, exception.Code);
        }

        // ----- Tạo công việc (FR-TSK-01, 02, BR-TSK-01) -----

        [Fact]
        public async Task Create_InSameDepartment_StartsAsTodo_AndSortOrderEqualsId()
        {
            var context = new Context();

            var result = await context.Service.CreateAsync(AssignerId, false, Request());

            Assert.Equal(WorkTaskStatus.Todo, result.Task.Status);
            Assert.Equal(AssignerId, result.Task.Assigner.Id);
            Assert.Equal(AssigneeId, result.Task.Assignee.Id);
            Assert.Equal(result.Task.Id, (int)context.Repository.Tasks.Single(t => t.Id == result.Task.Id).SortOrder);
        }

        [Fact]
        public async Task Create_ForYourself_IsAllowed_ButRequireApprovalIsRejected()
        {
            var context = new Context();

            var own = await context.Service.CreateAsync(AssignerId, false, Request(AssignerId));
            await AssertErrorAsync(ErrorCodes.ValidationError,
                () => context.Service.CreateAsync(AssignerId, false, Request(AssignerId, requireApproval: true)));

            Assert.Equal(AssignerId, own.Task.Assignee.Id);
        }

        [Fact]
        public async Task Create_ForSomeoneInAnotherDepartment_IsOutOfScope_UnlessDepartmentHeadOrAdmin()
        {
            var context = new Context();

            await AssertErrorAsync(ErrorCodes.AssigneeOutOfScope, () => context.Service.CreateAsync(AssignerId, false, Request(OtherDepartmentId)));
            var byHead = await context.Service.CreateAsync(DepartmentHeadId, false, Request(OtherDepartmentId));
            var byAdmin = await context.Service.CreateAsync(AdminId, true, Request(OtherDepartmentId));

            Assert.Equal(OtherDepartmentId, byHead.Task.Assignee.Id);
            Assert.Equal(OtherDepartmentId, byAdmin.Task.Assignee.Id);
        }

        [Fact]
        public async Task Create_ForInactiveOrUnknownUser_IsRejected()
        {
            var context = new Context();

            await AssertErrorAsync(ErrorCodes.UserInactive, () => context.Service.CreateAsync(AssignerId, false, Request(InactiveId)));
            await AssertErrorAsync(ErrorCodes.ValidationError, () => context.Service.CreateAsync(AssignerId, false, Request(999)));
        }

        [Fact]
        public async Task Create_DueDateBeforeStartDate_IsRejected_ButMissingDatesAreAllowed()
        {
            var context = new Context();
            var invalid = Request();
            invalid.StartDate = new DateOnly(2026, 10, 20);
            invalid.DueDate = new DateOnly(2026, 10, 10);

            await AssertErrorAsync(ErrorCodes.ValidationError, () => context.Service.CreateAsync(AssignerId, false, invalid));
            var withoutDates = await context.Service.CreateAsync(AssignerId, false, Request());

            Assert.Null(withoutDates.Task.DueDate);
            Assert.False(withoutDates.Task.IsOverdue);
        }

        [Fact]
        public async Task Create_InProject_RequiresMemberCreatorAndMemberAssignee()
        {
            var context = new Context();

            var ok = await context.Service.CreateAsync(ProjectLeadId, false, Request(AssigneeId, projectId: 1));
            await AssertErrorAsync(ErrorCodes.AssigneeOutOfScope, () => context.Service.CreateAsync(ProjectLeadId, false, Request(ParticipantId, projectId: 1)));
            await AssertErrorAsync(ErrorCodes.NotFound, () => context.Service.CreateAsync(AssignerId, false, Request(AssigneeId, projectId: 1)));
            await AssertErrorAsync(ErrorCodes.ProjectArchived, () => context.Service.CreateAsync(ProjectLeadId, false, Request(AssigneeId, projectId: 2)));

            Assert.Equal("Dự án A", ok.Task.ProjectName);
        }

        // ----- Xem công việc (BR-TSK-06) -----

        [Theory]
        [InlineData(AssignerId, true)]
        [InlineData(AssigneeId, true)]
        [InlineData(ProjectMemberId, true)]
        [InlineData(AdminId, true)]
        [InlineData(ParticipantId, true)]
        [InlineData(DepartmentHeadId, true)]
        [InlineData(OtherDepartmentId, false)]
        public async Task Get_IsLimitedToPeopleWhoMayView(int viewerId, bool canView)
        {
            var context = new Context();
            // Công việc của dự án 1 và của cuộc họp 5; người được giao thuộc phòng ban Kinh doanh (do DepartmentHeadId quản lý)
            var task = NewTask(1, projectId: 1, assigneeId: OtherDepartmentId);
            task.MeetingId = 5;
            context.Repository.Seed(task);
            context.Repository.MeetingParticipants.Add((5, ParticipantId));

            // OtherDepartmentId vừa là người được giao nên xem được; kiểm người không liên quan bằng công việc khác
            var unrelated = NewTask(2);
            context.Repository.Seed(unrelated);

            if (viewerId == OtherDepartmentId)
            {
                await AssertErrorAsync(ErrorCodes.NotFound, () => context.Service.GetAsync(2, viewerId, false));
                return;
            }

            if (canView)
            {
                var result = await context.Service.GetAsync(1, viewerId, viewerId == AdminId);
                Assert.Equal(1, result.Task.Id);
            }
        }

        [Fact]
        public async Task Get_ByPersonWithNoRelation_IsNotFound()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1));

            await AssertErrorAsync(ErrorCodes.NotFound, () => context.Service.GetAsync(1, OtherDepartmentId, false));
            await AssertErrorAsync(ErrorCodes.NotFound, () => context.Service.GetAsync(99, AdminId, true));
        }

        [Fact]
        public async Task Get_MarksOverdueOnlyWhenDueDateHasPassedAndTaskIsOpen()
        {
            var context = new Context();
            var late = NewTask(1);
            late.DueDate = new DateOnly(2026, 10, 11);
            var today = NewTask(2);
            today.DueDate = new DateOnly(2026, 10, 12);
            var lateButDone = NewTask(3, WorkTaskStatus.Done);
            lateButDone.DueDate = new DateOnly(2026, 10, 1);
            var noDueDate = NewTask(4);
            context.Repository.Seed(late, today, lateButDone, noDueDate);

            Assert.True((await context.Service.GetAsync(1, AssigneeId, false)).Task.IsOverdue);
            Assert.False((await context.Service.GetAsync(2, AssigneeId, false)).Task.IsOverdue);
            Assert.False((await context.Service.GetAsync(3, AssigneeId, false)).Task.IsOverdue);
            Assert.False((await context.Service.GetAsync(4, AssigneeId, false)).Task.IsOverdue);
        }

        [Fact]
        public async Task Get_ReportsAllowedTransitionsAndPermissionsForTheViewer()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, WorkTaskStatus.InProgress), NewTask(2, WorkTaskStatus.InProgress, requireApproval: true));

            var assigneeWithoutApproval = (await context.Service.GetAsync(1, AssigneeId, false)).Task;
            var assigneeWithApproval = (await context.Service.GetAsync(2, AssigneeId, false)).Task;
            var assigner = (await context.Service.GetAsync(1, AssignerId, false)).Task;

            Assert.Equal(new[] { WorkTaskStatus.Todo, WorkTaskStatus.Done }, assigneeWithoutApproval.AllowedTransitions);
            Assert.Equal(new[] { WorkTaskStatus.Todo, WorkTaskStatus.Review }, assigneeWithApproval.AllowedTransitions);
            Assert.Equal(new[] { WorkTaskStatus.Todo, WorkTaskStatus.Done, WorkTaskStatus.Cancelled }, assigner.AllowedTransitions);
            Assert.False(assigneeWithoutApproval.CanEdit);
            Assert.True(assigner.CanEdit);
            Assert.False(assigner.CanDelete);
        }

        // ----- Sửa công việc (FR-TSK-03, BR-TSK-07, BR-TSK-08, BR-TSK-09) -----

        [Fact]
        public async Task Update_ByAssignee_IsForbidden_ButByAssignerOrProjectLeadOrAdminIsAllowed()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, projectId: 1));

            await AssertErrorAsync(ErrorCodes.Forbidden, () => context.Service.UpdateAsync(1, AssigneeId, false, RowVersion, Request(projectId: 1, title: "A")));
            await context.Service.UpdateAsync(1, AssignerId, false, RowVersion, Request(projectId: 1, title: "B"));
            await context.Service.UpdateAsync(1, ProjectLeadId, false, RowVersion, Request(projectId: 1, title: "C"));
            var byAdmin = await context.Service.UpdateAsync(1, AdminId, true, RowVersion, Request(projectId: 1, title: "D"));

            Assert.Equal("D", byAdmin.Task.Title);
        }

        [Fact]
        public async Task Update_RecordsHistoryOnlyForChangedFields()
        {
            var context = new Context();
            var task = NewTask(1);
            task.Description = "Mô tả cũ";
            context.Repository.Seed(task);
            var request = Request(AssigneeId, title: "Tiêu đề mới");
            request.Description = "Mô tả cũ";
            request.Priority = TaskPriority.Urgent;
            request.DueDate = new DateOnly(2026, 10, 30);

            await context.Service.UpdateAsync(1, AssignerId, false, RowVersion, request);

            Assert.Equal(
                new[] { TaskHistoryField.Title, TaskHistoryField.DueDate, TaskHistoryField.Priority },
                context.Repository.Histories.Select(h => h.Field).OrderBy(f => (int)f));
            var title = context.Repository.Histories.Single(h => h.Field == TaskHistoryField.Title);
            Assert.Equal("Công việc 1", title.OldValue);
            Assert.Equal("Tiêu đề mới", title.NewValue);
            Assert.Equal(AssignerId, title.UserId);
        }

        [Fact]
        public async Task Update_ClosedTask_ArchivedProject_StaleVersion_AreRejected()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, WorkTaskStatus.Done), NewTask(2, WorkTaskStatus.Cancelled), NewTask(3, projectId: 2), NewTask(4));

            await AssertErrorAsync(ErrorCodes.TaskClosed, () => context.Service.UpdateAsync(1, AssignerId, false, RowVersion, Request()));
            await AssertErrorAsync(ErrorCodes.TaskClosed, () => context.Service.UpdateAsync(2, AssignerId, false, RowVersion, Request()));
            await AssertErrorAsync(ErrorCodes.ProjectArchived, () => context.Service.UpdateAsync(3, ProjectLeadId, false, RowVersion, Request(projectId: 2)));
            await AssertErrorAsync(ErrorCodes.ConcurrencyConflict,
                () => context.Service.UpdateAsync(4, AssignerId, false, new byte[] { 9, 9, 9, 9, 9, 9, 9, 9 }, Request()));
        }

        [Fact]
        public async Task Update_ChangingAssigneeToTheAssigner_TurnsApprovalOff()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, requireApproval: true));

            var result = await context.Service.UpdateAsync(1, AssignerId, false, RowVersion, Request(AssignerId, requireApproval: true));

            Assert.Equal(AssignerId, result.Task.Assignee.Id);
            Assert.False(result.Task.RequireApproval);
            Assert.Contains(context.Repository.Histories, h => h.Field == TaskHistoryField.RequireApproval);
        }

        [Fact]
        public async Task Update_ApprovalCannotChangeWhileInReview()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, WorkTaskStatus.Review, requireApproval: true));

            await AssertErrorAsync(ErrorCodes.ValidationError,
                () => context.Service.UpdateAsync(1, AssignerId, false, RowVersion, Request(requireApproval: false)));
        }

        [Fact]
        public async Task Update_NewAssigneeMustBeInScopeOfTheEditor()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1));

            await AssertErrorAsync(ErrorCodes.AssigneeOutOfScope, () => context.Service.UpdateAsync(1, AssignerId, false, RowVersion, Request(OtherDepartmentId)));
            var byAdmin = await context.Service.UpdateAsync(1, AdminId, true, RowVersion, Request(OtherDepartmentId));

            Assert.Equal(OtherDepartmentId, byAdmin.Task.Assignee.Id);
        }

        [Fact]
        public async Task Update_MovingTaskToProject_RequiresAssigneeToBeMember()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, assigneeId: AssignerId), NewTask(2));

            await AssertErrorAsync(ErrorCodes.NotFound, () => context.Service.UpdateAsync(1, AssignerId, false, RowVersion, Request(AssignerId, projectId: 1)));
            var moved = await context.Service.UpdateAsync(2, AdminId, true, RowVersion, Request(AssigneeId, projectId: 1));

            Assert.Equal(1, moved.Task.ProjectId);
        }

        [Fact]
        public async Task Update_ByAdminWithoutContextRole_WritesAdminOverride()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1));

            await context.Service.UpdateAsync(1, AssignerId, false, RowVersion, Request(title: "Do người giao sửa"));
            Assert.Empty(context.ActivityLog.Entries);
            await context.Service.UpdateAsync(1, AdminId, true, RowVersion, Request(title: "Do Admin sửa"));

            var entry = Assert.Single(context.ActivityLog.Entries);
            Assert.Equal(ActivityActions.AdminOverride, entry.Action);
            Assert.True(entry.IsAdminOverride);
        }

        // ----- Đổi trạng thái (FR-TSK-04, bảng 6.14, BR-TSK-03) -----

        private static ChangeTaskStatusRequestDTO Status(WorkTaskStatus status, string? reason = null) => new() { Status = status, Reason = reason };

        [Fact]
        public async Task ChangeStatus_TodoToInProgress_ByAssigneeOrAssigner_ButNotByAnotherMember()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, projectId: 1), NewTask(2, projectId: 1));

            var byAssignee = await context.Service.ChangeStatusAsync(1, AssigneeId, false, RowVersion, Status(WorkTaskStatus.InProgress));
            var byAssigner = await context.Service.ChangeStatusAsync(2, AssignerId, false, RowVersion, Status(WorkTaskStatus.InProgress));
            context.Repository.Seed(NewTask(3, projectId: 1));
            await AssertErrorAsync(ErrorCodes.Forbidden, () => context.Service.ChangeStatusAsync(3, ProjectMemberId, false, RowVersion, Status(WorkTaskStatus.InProgress)));

            Assert.Equal(WorkTaskStatus.InProgress, byAssignee.Task.Status);
            Assert.Equal(WorkTaskStatus.InProgress, byAssigner.Task.Status);
        }

        [Fact]
        public async Task ChangeStatus_RecordsHistoryWithReason()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1));

            await context.Service.ChangeStatusAsync(1, AssignerId, false, RowVersion, Status(WorkTaskStatus.Cancelled, "Không còn cần thiết"));

            var history = Assert.Single(context.Repository.Histories);
            Assert.Equal(TaskHistoryField.Status, history.Field);
            Assert.Equal("Todo", history.OldValue);
            Assert.Equal("Cancelled", history.NewValue);
            Assert.Equal("Không còn cần thiết", history.Note);
        }

        [Theory]
        [InlineData(WorkTaskStatus.Todo, WorkTaskStatus.Done)]
        [InlineData(WorkTaskStatus.Todo, WorkTaskStatus.Review)]
        [InlineData(WorkTaskStatus.Todo, WorkTaskStatus.Todo)]
        [InlineData(WorkTaskStatus.Done, WorkTaskStatus.Todo)]
        [InlineData(WorkTaskStatus.Cancelled, WorkTaskStatus.Done)]
        public async Task ChangeStatus_PairsOutsideTheTable_AreInvalid(WorkTaskStatus from, WorkTaskStatus to)
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, from));

            await AssertErrorAsync(ErrorCodes.InvalidStatusTransition, () => context.Service.ChangeStatusAsync(1, AssignerId, false, RowVersion, Status(to, "Lý do")));
        }

        [Fact]
        public async Task ChangeStatus_InProgressToReview_NeedsApproval_AndOnlyTheAssigneeMaySend()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, WorkTaskStatus.InProgress), NewTask(2, WorkTaskStatus.InProgress, requireApproval: true));

            await AssertErrorAsync(ErrorCodes.InvalidStatusTransition, () => context.Service.ChangeStatusAsync(1, AssigneeId, false, RowVersion, Status(WorkTaskStatus.Review)));
            await AssertErrorAsync(ErrorCodes.Forbidden, () => context.Service.ChangeStatusAsync(2, AssignerId, false, RowVersion, Status(WorkTaskStatus.Review)));
            var sent = await context.Service.ChangeStatusAsync(2, AssigneeId, false, RowVersion, Status(WorkTaskStatus.Review));

            Assert.Equal(WorkTaskStatus.Review, sent.Task.Status);
        }

        [Fact]
        public async Task ChangeStatus_InProgressToDone_IsRejectedWhenApprovalIsRequired()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, WorkTaskStatus.InProgress, requireApproval: true));

            await AssertErrorAsync(ErrorCodes.InvalidStatusTransition, () => context.Service.ChangeStatusAsync(1, AssigneeId, false, RowVersion, Status(WorkTaskStatus.Done)));
        }

        [Fact]
        public async Task ChangeStatus_ToDone_SetsProgressAndCompletedAt_AndReopenClearsCompletedAt()
        {
            var context = new Context();
            var task = NewTask(1, WorkTaskStatus.InProgress);
            task.Progress = 40;
            context.Repository.Seed(task);

            var done = await context.Service.ChangeStatusAsync(1, AssigneeId, false, RowVersion, Status(WorkTaskStatus.Done));
            await AssertErrorAsync(ErrorCodes.ValidationError, () => context.Service.ChangeStatusAsync(1, AssignerId, false, RowVersion, Status(WorkTaskStatus.InProgress)));
            var reopened = await context.Service.ChangeStatusAsync(1, AssignerId, false, RowVersion, Status(WorkTaskStatus.InProgress, "Còn thiếu số liệu"));

            Assert.Equal(100, done.Task.Progress);
            Assert.Equal(Now.UtcDateTime, done.Task.CompletedAt);
            Assert.Null(reopened.Task.CompletedAt);
            Assert.Equal(100, reopened.Task.Progress);
            Assert.Contains(context.Repository.Histories, h => h.Field == TaskHistoryField.Progress && h.OldValue == "40" && h.NewValue == "100");
        }

        [Fact]
        public async Task ChangeStatus_Cancel_NeedsReasonAndAssigner_AndRestoreClearsReason()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, WorkTaskStatus.InProgress));

            await AssertErrorAsync(ErrorCodes.ValidationError, () => context.Service.ChangeStatusAsync(1, AssignerId, false, RowVersion, Status(WorkTaskStatus.Cancelled)));
            await AssertErrorAsync(ErrorCodes.Forbidden, () => context.Service.ChangeStatusAsync(1, AssigneeId, false, RowVersion, Status(WorkTaskStatus.Cancelled, "Muốn hủy")));
            var cancelled = await context.Service.ChangeStatusAsync(1, AssignerId, false, RowVersion, Status(WorkTaskStatus.Cancelled, "Dự án dừng"));
            var restored = await context.Service.ChangeStatusAsync(1, AssignerId, false, RowVersion, Status(WorkTaskStatus.Todo));

            Assert.Equal("Dự án dừng", cancelled.Task.CancelReason);
            Assert.Null(restored.Task.CancelReason);
            Assert.Equal(WorkTaskStatus.Todo, restored.Task.Status);
        }

        [Fact]
        public async Task ChangeStatus_ProjectLeadHasTheAssignersRights_ButCannotApproveReview()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, WorkTaskStatus.InProgress, projectId: 1), NewTask(2, WorkTaskStatus.Review, projectId: 1, requireApproval: true));

            var cancelled = await context.Service.ChangeStatusAsync(1, ProjectLeadId, false, RowVersion, Status(WorkTaskStatus.Cancelled, "Dừng dự án"));
            await AssertErrorAsync(ErrorCodes.Forbidden, () => context.Service.ChangeStatusAsync(2, ProjectLeadId, false, RowVersion, Status(WorkTaskStatus.Done)));

            Assert.Equal(WorkTaskStatus.Cancelled, cancelled.Task.Status);
        }

        [Fact]
        public async Task ChangeStatus_FromReview_AssigneeCanWithdraw_ButApprovalGoesThroughReview()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, WorkTaskStatus.Review, requireApproval: true), NewTask(2, WorkTaskStatus.Review, requireApproval: true));

            var withdrawn = await context.Service.ChangeStatusAsync(1, AssigneeId, false, RowVersion, Status(WorkTaskStatus.InProgress));
            await AssertErrorAsync(ErrorCodes.Forbidden, () => context.Service.ChangeStatusAsync(2, AssignerId, false, RowVersion, Status(WorkTaskStatus.Done)));
            await AssertErrorAsync(ErrorCodes.Forbidden, () => context.Service.ChangeStatusAsync(2, AssignerId, false, RowVersion, Status(WorkTaskStatus.InProgress)));

            Assert.Equal(WorkTaskStatus.InProgress, withdrawn.Task.Status);
        }

        // ----- Duyệt công việc (FR-TSK-05, bảng 6.14 T5, T6) -----

        private static ReviewTaskRequestDTO Approve(bool approved, string? note = null) => new() { Approved = approved, Note = note };

        [Fact]
        public async Task Review_Approve_MakesTaskDone_WithProgress100_AndCompletedAt()
        {
            var context = new Context();
            var task = NewTask(1, WorkTaskStatus.Review, requireApproval: true);
            task.Progress = 60;
            context.Repository.Seed(task);

            var result = await context.Service.ReviewAsync(1, AssignerId, false, RowVersion, Approve(true));

            Assert.Equal(WorkTaskStatus.Done, result.Task.Status);
            Assert.Equal(100, result.Task.Progress);
            Assert.Equal(Now.UtcDateTime, result.Task.CompletedAt);
            Assert.Contains(context.Repository.Histories, h => h.Field == TaskHistoryField.Status && h.OldValue == "Review" && h.NewValue == "Done");
            Assert.Contains(context.Repository.Histories, h => h.Field == TaskHistoryField.Progress && h.OldValue == "60" && h.NewValue == "100");
        }

        [Fact]
        public async Task Review_Return_NeedsNote_AndSendsTaskBackToInProgress()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, WorkTaskStatus.Review, requireApproval: true));

            await AssertErrorAsync(ErrorCodes.ValidationError, () => context.Service.ReviewAsync(1, AssignerId, false, RowVersion, Approve(false)));
            var result = await context.Service.ReviewAsync(1, AssignerId, false, RowVersion, Approve(false, "Thiếu số liệu quý 3"));

            Assert.Equal(WorkTaskStatus.InProgress, result.Task.Status);
            Assert.Null(result.Task.CompletedAt);
            var history = context.Repository.Histories.Single(h => h.Field == TaskHistoryField.Status);
            Assert.Equal("Thiếu số liệu quý 3", history.Note);
        }

        [Fact]
        public async Task Review_OnlyTheAssignerMayReview_NotTheAssigneeProjectLeadOrAdmin()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, WorkTaskStatus.Review, projectId: 1, requireApproval: true));

            await AssertErrorAsync(ErrorCodes.Forbidden, () => context.Service.ReviewAsync(1, AssigneeId, false, RowVersion, Approve(true)));
            await AssertErrorAsync(ErrorCodes.Forbidden, () => context.Service.ReviewAsync(1, ProjectLeadId, false, RowVersion, Approve(true)));
            await AssertErrorAsync(ErrorCodes.Forbidden, () => context.Service.ReviewAsync(1, AdminId, true, RowVersion, Approve(true)));
            await AssertErrorAsync(ErrorCodes.NotFound, () => context.Service.ReviewAsync(1, ParticipantId, false, RowVersion, Approve(true)));
        }

        [Fact]
        public async Task Review_WhenNotInReview_StaleVersion_OrArchivedProject_IsRejected()
        {
            var context = new Context();
            context.Repository.Seed(
                NewTask(1, WorkTaskStatus.InProgress, requireApproval: true),
                NewTask(2, WorkTaskStatus.Review, requireApproval: true),
                NewTask(3, WorkTaskStatus.Review, projectId: 2, requireApproval: true));

            await AssertErrorAsync(ErrorCodes.InvalidStatusTransition, () => context.Service.ReviewAsync(1, AssignerId, false, RowVersion, Approve(true)));
            await AssertErrorAsync(ErrorCodes.ConcurrencyConflict,
                () => context.Service.ReviewAsync(2, AssignerId, false, new byte[] { 9, 9, 9, 9, 9, 9, 9, 9 }, Approve(true)));
            await AssertErrorAsync(ErrorCodes.ProjectArchived, () => context.Service.ReviewAsync(3, AssignerId, false, RowVersion, Approve(true)));
        }

        [Fact]
        public async Task Get_CanReview_IsTrueOnlyForTheAssignerWhileInReview()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, WorkTaskStatus.Review, requireApproval: true), NewTask(2, WorkTaskStatus.InProgress, requireApproval: true));

            Assert.True((await context.Service.GetAsync(1, AssignerId, false)).Task.CanReview);
            Assert.False((await context.Service.GetAsync(1, AssigneeId, false)).Task.CanReview);
            Assert.False((await context.Service.GetAsync(1, AdminId, true)).Task.CanReview);
            Assert.False((await context.Service.GetAsync(2, AssignerId, false)).Task.CanReview);
        }

        // ----- Thông báo của công việc (bảng 6.15) -----

        [Fact]
        public async Task Create_NotifiesTheAssignee_WithLinkToTheTask()
        {
            var context = new Context();
            var request = Request();
            request.DueDate = new DateOnly(2026, 10, 20);

            var result = await context.Service.CreateAsync(AssignerId, false, request);

            var entry = Assert.Single(context.Notifications.Entries);
            Assert.Equal(NotificationTypes.TaskAssigned, entry.Type);
            Assert.Equal(new[] { AssigneeId }, entry.RecipientIds);
            Assert.Equal(AssignerId, entry.ActorId);
            Assert.Equal("Task", entry.EntityType);
            Assert.Equal(result.Task.Id, entry.EntityId);
            Assert.Equal($"/Tasks/Details/{result.Task.Id}", entry.Link);
            Assert.Contains("20/10/2026", entry.Message);
        }

        [Fact]
        public async Task Update_OtherFields_SendsTaskUpdatedToAssignerAndAssignee_ListingWhatChanged()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1));
            var request = Request(title: "Công việc 1");
            request.Priority = TaskPriority.High;
            request.DueDate = new DateOnly(2026, 10, 20);

            await context.Service.UpdateAsync(1, AssignerId, false, RowVersion, request);

            var entry = Assert.Single(context.Notifications.Entries);
            Assert.Equal(NotificationTypes.TaskUpdated, entry.Type);
            Assert.Equal(new[] { AssignerId, AssigneeId }, entry.RecipientIds);
            Assert.Equal(AssignerId, entry.ActorId);
            Assert.Contains("hạn chót, độ ưu tiên", entry.Message);
        }

        [Fact]
        public async Task Update_NewAssignee_GetsTaskAssigned_AndIsLeftOutOfTaskUpdated()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, projectId: 1));

            await context.Service.UpdateAsync(1, ProjectLeadId, false, RowVersion, Request(ProjectMemberId, projectId: 1, title: "Tên mới"));

            Assert.Equal(2, context.Notifications.Entries.Count);
            var assigned = context.Notifications.Entries.Single(e => e.Type == NotificationTypes.TaskAssigned);
            Assert.Equal(new[] { ProjectMemberId }, assigned.RecipientIds);
            var updated = context.Notifications.Entries.Single(e => e.Type == NotificationTypes.TaskUpdated);
            Assert.Equal(new[] { AssignerId }, updated.RecipientIds);
        }

        [Fact]
        public async Task Update_WithoutAnyChange_SendsNothing()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1));

            await context.Service.UpdateAsync(1, AssignerId, false, RowVersion, Request(title: "Công việc 1"));

            Assert.Empty(context.Notifications.Entries);
        }

        [Fact]
        public async Task ChangeStatus_SendsTaskStatusChanged_WithOldAndNewStatus_AndReason()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, WorkTaskStatus.InProgress));

            await context.Service.ChangeStatusAsync(1, AssignerId, false, RowVersion, Status(WorkTaskStatus.Cancelled, "Dự án dừng"));

            var entry = Assert.Single(context.Notifications.Entries);
            Assert.Equal(NotificationTypes.TaskStatusChanged, entry.Type);
            Assert.Equal(new[] { AssignerId, AssigneeId }, entry.RecipientIds);
            Assert.Contains("từ Đang làm sang Đã hủy", entry.Message);
            Assert.Contains("Dự án dừng", entry.Message);
        }

        [Fact]
        public async Task ChangeStatus_SendForReview_NotifiesTheAssigner_AndWithdrawingSendsNothing()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, WorkTaskStatus.InProgress, requireApproval: true));

            await context.Service.ChangeStatusAsync(1, AssigneeId, false, RowVersion, Status(WorkTaskStatus.Review));
            await context.Service.ChangeStatusAsync(1, AssigneeId, false, RowVersion, Status(WorkTaskStatus.InProgress));

            var entry = Assert.Single(context.Notifications.Entries);
            Assert.Equal(NotificationTypes.TaskReviewRequested, entry.Type);
            Assert.Equal(new[] { AssignerId }, entry.RecipientIds);
        }

        [Theory]
        [InlineData(true, "chấp nhận")]
        [InlineData(false, "Thiếu số liệu quý 3")]
        public async Task Review_NotifiesTheAssignee_OfTheOutcome(bool approved, string expectedText)
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, WorkTaskStatus.Review, requireApproval: true));

            await context.Service.ReviewAsync(1, AssignerId, false, RowVersion, Approve(approved, approved ? null : "Thiếu số liệu quý 3"));

            var entry = Assert.Single(context.Notifications.Entries);
            Assert.Equal(NotificationTypes.TaskReviewed, entry.Type);
            Assert.Equal(new[] { AssigneeId }, entry.RecipientIds);
            Assert.Contains(expectedText, entry.Message);
        }

        [Fact]
        public async Task ProgressChecklistAndBoardOrder_SendNoNotification()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, WorkTaskStatus.InProgress));

            await context.Service.UpdateProgressAsync(1, AssigneeId, false, RowVersion, Progress(50));
            await context.Service.AddChecklistItemAsync(1, AssigneeId, false, NewItem("Thu thập yêu cầu"));
            await context.Service.MoveAsync(1, AssigneeId, false, new MoveTaskRequestDTO());

            Assert.Empty(context.Notifications.Entries);
        }

        // ----- % tiến độ (FR-TSK-06) và lịch sử thay đổi (FR-TSK-14) -----

        private static UpdateTaskProgressRequestDTO Progress(int value) => new() { Progress = value };

        [Fact]
        public async Task UpdateProgress_ByAssignee_SavesValue_AndRecordsHistory()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, WorkTaskStatus.InProgress));

            var result = await context.Service.UpdateProgressAsync(1, AssigneeId, false, RowVersion, Progress(60));

            Assert.Equal(60, result.Task.Progress);
            Assert.Equal(WorkTaskStatus.InProgress, result.Task.Status);
            var history = Assert.Single(context.Repository.Histories);
            Assert.Equal(TaskHistoryField.Progress, history.Field);
            Assert.Equal("0", history.OldValue);
            Assert.Equal("60", history.NewValue);
        }

        [Fact]
        public async Task UpdateProgress_OnlyTheAssignee_NotTheAssignerOrAdmin()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, WorkTaskStatus.InProgress));

            await AssertErrorAsync(ErrorCodes.Forbidden, () => context.Service.UpdateProgressAsync(1, AssignerId, false, RowVersion, Progress(10)));
            await AssertErrorAsync(ErrorCodes.Forbidden, () => context.Service.UpdateProgressAsync(1, AdminId, true, RowVersion, Progress(10)));
            await AssertErrorAsync(ErrorCodes.NotFound, () => context.Service.UpdateProgressAsync(1, ParticipantId, false, RowVersion, Progress(10)));
        }

        [Theory]
        [InlineData(WorkTaskStatus.Done)]
        [InlineData(WorkTaskStatus.Cancelled)]
        public async Task UpdateProgress_OnClosedTask_IsRejected(WorkTaskStatus status)
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, status));

            await AssertErrorAsync(ErrorCodes.TaskClosed, () => context.Service.UpdateProgressAsync(1, AssigneeId, false, RowVersion, Progress(10)));
        }

        [Fact]
        public async Task UpdateProgress_StaleVersion_OrArchivedProject_IsRejected_AndSameValueLeavesNoHistory()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1), NewTask(2, projectId: 2));

            await AssertErrorAsync(ErrorCodes.ConcurrencyConflict,
                () => context.Service.UpdateProgressAsync(1, AssigneeId, false, new byte[] { 9, 9, 9, 9, 9, 9, 9, 9 }, Progress(10)));
            await AssertErrorAsync(ErrorCodes.ProjectArchived, () => context.Service.UpdateProgressAsync(2, AssigneeId, false, RowVersion, Progress(10)));
            await context.Service.UpdateProgressAsync(1, AssigneeId, false, RowVersion, Progress(0));

            Assert.Empty(context.Repository.Histories);
        }

        [Fact]
        public async Task Get_CanUpdateProgress_IsTrueOnlyForTheAssigneeOfAnOpenTask()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, WorkTaskStatus.Review, requireApproval: true), NewTask(2, WorkTaskStatus.Done));

            Assert.True((await context.Service.GetAsync(1, AssigneeId, false)).Task.CanUpdateProgress);
            Assert.False((await context.Service.GetAsync(1, AssignerId, false)).Task.CanUpdateProgress);
            Assert.False((await context.Service.GetAsync(2, AssigneeId, false)).Task.CanUpdateProgress);
        }

        [Fact]
        public async Task History_ListsNewestFirst_WithWhoChanged_AndNamesForAssigneeAndProject()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1));
            await context.Service.UpdateAsync(1, AdminId, true, RowVersion, Request(AssigneeId, projectId: 1, title: "Tên mới"));
            await context.Service.ChangeStatusAsync(1, AssigneeId, false, RowVersion, Status(WorkTaskStatus.InProgress));

            var page = await context.Service.GetHistoryAsync(1, AssigneeId, false, 1, 20);

            Assert.Equal(3, page.TotalItems);
            Assert.Equal(TaskHistoryField.Status, page.Items[0].Field);
            Assert.Equal("Người được giao", page.Items[0].User.FullName);
            var project = page.Items.Single(h => h.Field == TaskHistoryField.ProjectId);
            Assert.Null(project.OldName);
            Assert.Equal("Dự án A", project.NewName);
            var title = page.Items.Single(h => h.Field == TaskHistoryField.Title);
            Assert.Equal("Tên mới", title.NewValue);
            Assert.Null(title.NewName);
        }

        [Fact]
        public async Task History_ShowsAssigneeNames_HidesProjectNameFromNonMembers_AndPages()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, projectId: 1));
            await context.Service.UpdateAsync(1, ProjectLeadId, false, RowVersion, Request(ProjectMemberId, projectId: 1, title: "Công việc 1"));
            await context.Service.UpdateAsync(1, AdminId, true, RowVersion, Request(ProjectMemberId, title: "Công việc 1"));

            var forAssigner = await context.Service.GetHistoryAsync(1, AssignerId, false, 1, 1);
            var second = await context.Service.GetHistoryAsync(1, AssignerId, false, 2, 1);

            Assert.Equal(2, forAssigner.TotalItems);
            Assert.Equal(2, forAssigner.TotalPages);
            var project = Assert.Single(forAssigner.Items);
            Assert.Equal(TaskHistoryField.ProjectId, project.Field);
            Assert.Equal("Dự án khác", project.OldName);
            var assignee = Assert.Single(second.Items);
            Assert.Equal("Người được giao", assignee.OldName);
            Assert.Equal("Thành viên dự án", assignee.NewName);
        }

        [Fact]
        public async Task History_OfATaskYouCannotSee_IsNotFound()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1));

            await AssertErrorAsync(ErrorCodes.NotFound, () => context.Service.GetHistoryAsync(1, ParticipantId, false, 1, 20));
            await AssertErrorAsync(ErrorCodes.NotFound, () => context.Service.GetHistoryAsync(99, AssignerId, false, 1, 20));
        }

        // ----- Checklist (FR-TSK-10, BR-TSK-11) -----

        private static AddChecklistItemRequestDTO NewItem(string content) => new() { Content = content };

        [Fact]
        public async Task Checklist_Add_AppendsItemsInOrder_AndTaskDetailCarriesThem()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1));

            var first = await context.Service.AddChecklistItemAsync(1, AssigneeId, false, NewItem("Thu thập yêu cầu"));
            var second = await context.Service.AddChecklistItemAsync(1, AssignerId, false, NewItem("  Soạn bản nháp  "));
            var task = (await context.Service.GetAsync(1, AssigneeId, false)).Task;

            Assert.False(first.IsDone);
            Assert.True(second.SortOrder > first.SortOrder);
            Assert.Equal(new[] { "Thu thập yêu cầu", "Soạn bản nháp" }, task.Checklist.Select(c => c.Content));
            Assert.True(task.CanManageChecklist);
        }

        [Fact]
        public async Task Checklist_Update_ChangesContentDoneFlagAndOrder()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1));
            var first = await context.Service.AddChecklistItemAsync(1, AssigneeId, false, NewItem("Thu thập yêu cầu"));
            var second = await context.Service.AddChecklistItemAsync(1, AssigneeId, false, NewItem("Soạn bản nháp"));

            var kept = await context.Service.UpdateChecklistItemAsync(1, first.Id, AssigneeId, false,
                new UpdateChecklistItemRequestDTO { Content = "Thu thập yêu cầu các phòng ban", IsDone = true });
            await context.Service.UpdateChecklistItemAsync(1, second.Id, AssigneeId, false,
                new UpdateChecklistItemRequestDTO { Content = second.Content, SortOrder = first.SortOrder - 1 });
            var list = await context.Service.GetChecklistAsync(1, AssignerId, false);

            Assert.True(kept.IsDone);
            Assert.Equal(first.SortOrder, kept.SortOrder);
            Assert.Equal(new[] { "Soạn bản nháp", "Thu thập yêu cầu các phòng ban" }, list.Select(c => c.Content));
        }

        [Fact]
        public async Task Checklist_Delete_RemovesTheItem_AndUnknownItemIsNotFound()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1), NewTask(2));
            var item = await context.Service.AddChecklistItemAsync(1, AssigneeId, false, NewItem("Thu thập yêu cầu"));

            await AssertErrorAsync(ErrorCodes.NotFound, () => context.Service.DeleteChecklistItemAsync(2, item.Id, AssigneeId, false));
            await AssertErrorAsync(ErrorCodes.NotFound, () => context.Service.UpdateChecklistItemAsync(1, 99, AssigneeId, false,
                new UpdateChecklistItemRequestDTO { Content = "Không có" }));
            await context.Service.DeleteChecklistItemAsync(1, item.Id, AssigneeId, false);

            Assert.Empty(await context.Service.GetChecklistAsync(1, AssigneeId, false));
        }

        [Fact]
        public async Task Checklist_OnlyAssignerAssigneeOrAdminMayChange_OthersMayOnlyRead()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, projectId: 1));
            await context.Service.AddChecklistItemAsync(1, AssigneeId, false, NewItem("Thu thập yêu cầu"));

            await AssertErrorAsync(ErrorCodes.Forbidden, () => context.Service.AddChecklistItemAsync(1, ProjectMemberId, false, NewItem("Việc khác")));
            await AssertErrorAsync(ErrorCodes.Forbidden, () => context.Service.AddChecklistItemAsync(1, ProjectLeadId, false, NewItem("Việc khác")));
            await AssertErrorAsync(ErrorCodes.NotFound, () => context.Service.AddChecklistItemAsync(1, ParticipantId, false, NewItem("Việc khác")));
            await AssertErrorAsync(ErrorCodes.NotFound, () => context.Service.GetChecklistAsync(1, ParticipantId, false));
            var forMember = (await context.Service.GetAsync(1, ProjectMemberId, false)).Task;

            Assert.Single(forMember.Checklist);
            Assert.False(forMember.CanManageChecklist);
        }

        [Fact]
        public async Task Checklist_ByAdminOutsideTheTask_IsLogged_AndArchivedProjectIsRejected()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1), NewTask(2, projectId: 2));

            await context.Service.AddChecklistItemAsync(1, AdminId, true, NewItem("Kiểm tra hồ sơ"));
            await AssertErrorAsync(ErrorCodes.ProjectArchived, () => context.Service.AddChecklistItemAsync(2, AssigneeId, false, NewItem("Việc khác")));

            var entry = Assert.Single(context.ActivityLog.Entries);
            Assert.Equal(ActivityActions.AdminOverride, entry.Action);
            Assert.False((await context.Service.GetAsync(2, AssigneeId, false)).Task.CanManageChecklist);
        }

        // ----- Bảng Kanban (FR-TSK-07, FR-TSK-17) -----

        private static WorkTask Card(int id, WorkTaskStatus status, double sortOrder, int? projectId = null, int assigneeId = AssigneeId)
        {
            var task = NewTask(id, status, projectId, assigneeId: assigneeId);
            task.SortOrder = sortOrder;
            return task;
        }

        private static int[] CardIds(TaskBoardDTO board, WorkTaskStatus status)
        {
            return board.Columns.Single(c => c.Status == status).Tasks.Select(t => t.Id).ToArray();
        }

        [Fact]
        public async Task Board_Mine_HasFourColumns_OrderedBySortOrder_WithoutCancelledOrOthersTasks()
        {
            var context = new Context();
            context.Repository.Seed(
                Card(1, WorkTaskStatus.Todo, 3),
                Card(2, WorkTaskStatus.Todo, 1),
                Card(3, WorkTaskStatus.InProgress, 2),
                Card(4, WorkTaskStatus.Cancelled, 4),
                Card(5, WorkTaskStatus.Todo, 2, assigneeId: OtherDepartmentId));

            var board = await context.Service.GetBoardAsync(AssigneeId, false, null);

            Assert.Equal(
                new[] { WorkTaskStatus.Todo, WorkTaskStatus.InProgress, WorkTaskStatus.Review, WorkTaskStatus.Done },
                board.Columns.Select(c => c.Status));
            Assert.Equal(new[] { 2, 1 }, CardIds(board, WorkTaskStatus.Todo));
            Assert.Equal(new[] { 3 }, CardIds(board, WorkTaskStatus.InProgress));
            Assert.Empty(CardIds(board, WorkTaskStatus.Done));
            Assert.Null(board.ProjectId);
        }

        [Fact]
        public async Task Board_Card_CarriesETag_AllowedTransitions_AndOverdueFlag()
        {
            var context = new Context();
            var late = Card(1, WorkTaskStatus.InProgress, 1);
            late.DueDate = new DateOnly(2026, 10, 11);
            context.Repository.Seed(late);

            var board = await context.Service.GetBoardAsync(AssigneeId, false, null);

            var card = board.Columns.Single(c => c.Status == WorkTaskStatus.InProgress).Tasks.Single();
            Assert.True(card.IsOverdue);
            Assert.Equal(new[] { WorkTaskStatus.Todo, WorkTaskStatus.Done }, card.AllowedTransitions);
            Assert.Equal($"\"{Convert.ToBase64String(RowVersion)}\"", card.ETag);
        }

        [Fact]
        public async Task Board_ByProject_ShowsProjectTasks_ToMembersAndAdmin_ButNotToOutsiders()
        {
            var context = new Context();
            context.Repository.Seed(Card(1, WorkTaskStatus.Todo, 1, projectId: 1), Card(2, WorkTaskStatus.Todo, 2));

            var forMember = await context.Service.GetBoardAsync(ProjectMemberId, false, 1);
            var forAdmin = await context.Service.GetBoardAsync(AdminId, true, 1);
            await AssertErrorAsync(ErrorCodes.NotFound, () => context.Service.GetBoardAsync(OtherDepartmentId, false, 1));
            await AssertErrorAsync(ErrorCodes.NotFound, () => context.Service.GetBoardAsync(AssigneeId, false, 99));

            Assert.Equal("Dự án A", forMember.ProjectName);
            Assert.Equal(new[] { 1 }, CardIds(forMember, WorkTaskStatus.Todo));
            Assert.Equal(new[] { 1 }, CardIds(forAdmin, WorkTaskStatus.Todo));
        }

        [Fact]
        public async Task Board_Column_IsCappedAt100Cards_ButReportsTheTotal()
        {
            var context = new Context();
            context.Repository.Seed(Enumerable.Range(1, 105).Select(i => Card(i, WorkTaskStatus.Todo, i)).ToArray());

            var board = await context.Service.GetBoardAsync(AssigneeId, false, null);

            var column = board.Columns.Single(c => c.Status == WorkTaskStatus.Todo);
            Assert.Equal(TaskBoardDTO.MaxCardsPerColumn, column.Tasks.Count);
            Assert.Equal(105, column.TotalItems);
        }

        [Fact]
        public async Task Move_AfterAnotherCard_PlacesTheTaskBetweenThatCardAndTheNext()
        {
            var context = new Context();
            context.Repository.Seed(Card(1, WorkTaskStatus.Todo, 1), Card(2, WorkTaskStatus.Todo, 2), Card(3, WorkTaskStatus.Todo, 3));

            await context.Service.MoveAsync(3, AssigneeId, false, new MoveTaskRequestDTO { AfterTaskId = 1 });
            var board = await context.Service.GetBoardAsync(AssigneeId, false, null);

            Assert.Equal(new[] { 1, 3, 2 }, CardIds(board, WorkTaskStatus.Todo));
        }

        [Fact]
        public async Task Move_ToTheTop_OrToTheEnd_OfTheColumn()
        {
            var context = new Context();
            context.Repository.Seed(Card(1, WorkTaskStatus.Todo, 1), Card(2, WorkTaskStatus.Todo, 2), Card(3, WorkTaskStatus.Todo, 3));

            await context.Service.MoveAsync(3, AssigneeId, false, new MoveTaskRequestDTO());
            await context.Service.MoveAsync(1, AssigneeId, false, new MoveTaskRequestDTO { AfterTaskId = 2 });
            var board = await context.Service.GetBoardAsync(AssigneeId, false, null);

            Assert.Equal(new[] { 3, 2, 1 }, CardIds(board, WorkTaskStatus.Todo));
        }

        [Fact]
        public async Task Move_OnlyCardOfTheColumn_ToTheTop_KeepsItsSortOrder()
        {
            var context = new Context();
            context.Repository.Seed(Card(1, WorkTaskStatus.Todo, 7));

            await context.Service.MoveAsync(1, AssigneeId, false, new MoveTaskRequestDTO());

            Assert.Equal(7, context.Repository.Tasks.Single().SortOrder);
        }

        [Fact]
        public async Task Move_RejectsItself_AnotherColumn_UnknownOrInvisibleCard()
        {
            var context = new Context();
            context.Repository.Seed(
                Card(1, WorkTaskStatus.Todo, 1),
                Card(2, WorkTaskStatus.InProgress, 2),
                Card(3, WorkTaskStatus.Todo, 3, assigneeId: OtherDepartmentId));
            context.Repository.Tasks.Single(t => t.Id == 3).AssignerId = OtherDepartmentId;
            await context.Repository.SaveChangesAsync();

            await AssertErrorAsync(ErrorCodes.ValidationError, () => context.Service.MoveAsync(1, AssigneeId, false, new MoveTaskRequestDTO { AfterTaskId = 1 }));
            await AssertErrorAsync(ErrorCodes.ValidationError, () => context.Service.MoveAsync(1, AssigneeId, false, new MoveTaskRequestDTO { AfterTaskId = 2 }));
            await AssertErrorAsync(ErrorCodes.ValidationError, () => context.Service.MoveAsync(1, AssigneeId, false, new MoveTaskRequestDTO { AfterTaskId = 99 }));
            await AssertErrorAsync(ErrorCodes.ValidationError, () => context.Service.MoveAsync(1, AssigneeId, false, new MoveTaskRequestDTO { AfterTaskId = 3 }));
        }

        [Fact]
        public async Task Move_ByOutsider_IsNotFound_InArchivedProject_IsRejected_AndAdminOutsideTheTaskIsLogged()
        {
            var context = new Context();
            context.Repository.Seed(Card(1, WorkTaskStatus.Todo, 1), Card(2, WorkTaskStatus.Todo, 2, projectId: 2));

            await AssertErrorAsync(ErrorCodes.NotFound, () => context.Service.MoveAsync(1, ParticipantId, false, new MoveTaskRequestDTO()));
            await AssertErrorAsync(ErrorCodes.ProjectArchived, () => context.Service.MoveAsync(2, AssigneeId, false, new MoveTaskRequestDTO()));
            await context.Service.MoveAsync(1, AdminId, true, new MoveTaskRequestDTO());

            var entry = Assert.Single(context.ActivityLog.Entries);
            Assert.Equal(ActivityActions.AdminOverride, entry.Action);
        }

        [Fact]
        public async Task ChangeStatus_InArchivedProject_StaleVersion_AndByAdminOutsideTheTask()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, projectId: 2), NewTask(2), NewTask(3));

            await AssertErrorAsync(ErrorCodes.ProjectArchived, () => context.Service.ChangeStatusAsync(1, ProjectLeadId, false, RowVersion, Status(WorkTaskStatus.InProgress)));
            await AssertErrorAsync(ErrorCodes.ConcurrencyConflict,
                () => context.Service.ChangeStatusAsync(2, AssignerId, false, new byte[] { 9, 9, 9, 9, 9, 9, 9, 9 }, Status(WorkTaskStatus.InProgress)));
            await context.Service.ChangeStatusAsync(3, AdminId, true, RowVersion, Status(WorkTaskStatus.InProgress));

            var entry = Assert.Single(context.ActivityLog.Entries);
            Assert.Equal(ActivityActions.AdminOverride, entry.Action);
        }

        // ----- Xóa công việc (FR-TSK-16) -----

        [Fact]
        public async Task Delete_TodoTask_IsSoftDeleted_AndWritesLog()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1));

            await context.Service.DeleteAsync(1, AssignerId, false, RowVersion);

            Assert.True(context.Repository.Tasks.Single().IsDeleted);
            var entry = Assert.Single(context.ActivityLog.Entries);
            Assert.Equal(ActivityActions.TaskDeleted, entry.Action);
            Assert.False(entry.IsAdminOverride);
        }

        [Fact]
        public async Task Delete_OnlyForTodoOrCancelled_ByAssignerOrAdmin()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, WorkTaskStatus.InProgress), NewTask(2, WorkTaskStatus.Cancelled), NewTask(3), NewTask(4, WorkTaskStatus.Done));

            await AssertErrorAsync(ErrorCodes.TaskNotDeletable, () => context.Service.DeleteAsync(1, AssignerId, false, RowVersion));
            await AssertErrorAsync(ErrorCodes.TaskNotDeletable, () => context.Service.DeleteAsync(4, AssignerId, false, RowVersion));
            await AssertErrorAsync(ErrorCodes.Forbidden, () => context.Service.DeleteAsync(3, AssigneeId, false, RowVersion));
            await context.Service.DeleteAsync(2, AssignerId, false, RowVersion);
            await context.Service.DeleteAsync(3, AdminId, true, RowVersion);

            Assert.True(context.ActivityLog.Entries.Last().IsAdminOverride);
        }

        [Fact]
        public async Task Delete_InArchivedProject_OrWithStaleVersion_IsRejected()
        {
            var context = new Context();
            context.Repository.Seed(NewTask(1, projectId: 2), NewTask(2));

            await AssertErrorAsync(ErrorCodes.ProjectArchived, () => context.Service.DeleteAsync(1, AssignerId, false, RowVersion));
            await AssertErrorAsync(ErrorCodes.ConcurrencyConflict, () => context.Service.DeleteAsync(2, AssignerId, false, new byte[] { 9, 9, 9, 9, 9, 9, 9, 9 }));
        }

        // ----- Danh sách (FR-TSK-08) -----

        [Fact]
        public async Task GetList_ValidatesScopeAndSortParameters()
        {
            var context = new Context();

            await AssertErrorAsync(ErrorCodes.ValidationError, () => context.Service.GetListAsync(AssignerId, false, new TaskQueryDTO { Scope = TaskListScope.Project }));
            await AssertErrorAsync(ErrorCodes.ValidationError, () => context.Service.GetListAsync(AssignerId, false, new TaskQueryDTO { Scope = TaskListScope.Meeting }));
            await AssertErrorAsync(ErrorCodes.ValidationError, () => context.Service.GetListAsync(AssignerId, false, new TaskQueryDTO { SortBy = "assignee" }));
            await AssertErrorAsync(ErrorCodes.ValidationError, () => context.Service.GetListAsync(AssignerId, false, new TaskQueryDTO { SortDir = "up" }));
            await AssertErrorAsync(ErrorCodes.ValidationError,
                () => context.Service.GetListAsync(AssignerId, false, new TaskQueryDTO { DueFrom = new DateOnly(2026, 10, 20), DueTo = new DateOnly(2026, 10, 10) }));
        }

        [Fact]
        public async Task GetList_PassesVietnamTodayAndManagedDepartments_AndCapsPageSize()
        {
            var context = new Context();

            var result = await context.Service.GetListAsync(DepartmentHeadId, false, new TaskQueryDTO { PageSize = 1000, Overdue = true, SortBy = "priority", SortDir = "desc" });

            var criteria = context.Repository.LastCriteria!;
            Assert.Equal(new DateOnly(2026, 10, 12), criteria.Today);
            Assert.Equal(new[] { SalesDepartment }, criteria.ManagedDepartmentIds);
            Assert.Equal(TaskSortField.Priority, criteria.SortBy);
            Assert.True(criteria.Descending);
            Assert.Equal(TaskQueryDTO.MaxPageSize, result.PageSize);
        }

        [Fact]
        public async Task GetList_ForAdmin_DoesNotLookUpManagedDepartments()
        {
            var context = new Context();

            await context.Service.GetListAsync(AdminId, true, new TaskQueryDTO());

            Assert.True(context.Repository.LastCriteria!.IsAdmin);
            Assert.Empty(context.Repository.LastCriteria.ManagedDepartmentIds);
        }

        // ----- Dữ liệu giả -----

        private class FixedTimeProvider : TimeProvider
        {
            private readonly DateTimeOffset _now;

            public FixedTimeProvider(DateTimeOffset now)
            {
                _now = now;
            }

            public override DateTimeOffset GetUtcNow() => _now;
        }

        private class FakeDepartmentService : IDepartmentService
        {
            public Dictionary<int, List<int>> Managed { get; } = new();

            public Task<List<int>> GetManagedDepartmentIdsAsync(int userId)
            {
                return Task.FromResult(Managed.TryGetValue(userId, out var ids) ? ids : new List<int>());
            }

            public Task<List<DepartmentTreeNodeDTO>> GetTreeAsync() => throw new NotSupportedException();
            public Task<DepartmentDTO> GetAsync(int id) => throw new NotSupportedException();
            public Task<List<DepartmentMemberDTO>> GetMembersAsync(int id, bool isAdmin) => throw new NotSupportedException();
            public Task<DepartmentDTO> CreateAsync(SaveDepartmentRequestDTO request) => throw new NotSupportedException();
            public Task<DepartmentDTO> UpdateAsync(int id, SaveDepartmentRequestDTO request) => throw new NotSupportedException();
            public Task DeleteAsync(int id) => throw new NotSupportedException();
        }

        private class FakeTaskRepository : ITaskRepository
        {
            private readonly List<AppUser> _users;
            private readonly List<Project> _projects;

            public FakeTaskRepository(List<AppUser> users, List<Project> projects)
            {
                _users = users;
                _projects = projects;
            }

            public List<WorkTask> Tasks { get; } = new();
            public List<TaskHistory> Histories { get; } = new();
            public List<(int MeetingId, int UserId)> MeetingParticipants { get; } = new();
            public TaskSearchCriteria? LastCriteria { get; private set; }

            public void Seed(params WorkTask[] tasks)
            {
                foreach (var task in tasks)
                {
                    Link(task);
                    Tasks.Add(task);
                }
            }

            public Task<(List<WorkTask> Items, int TotalItems)> SearchAsync(TaskSearchCriteria criteria)
            {
                LastCriteria = criteria;
                return Task.FromResult((new List<WorkTask>(), 0));
            }

            // Giống truy vấn thật ở phần phạm vi (dự án hoặc việc được giao), trạng thái, thứ tự và giới hạn số thẻ;
            // quyền xem theo BR-TSK-06 thuộc về câu SQL nên không mô phỏng ở đây
            public Task<(List<WorkTask> Items, int TotalItems)> GetBoardColumnAsync(TaskBoardCriteria criteria)
            {
                var column = Tasks
                    .Where(t => !t.IsDeleted && t.Status == criteria.Status)
                    .Where(t => criteria.ProjectId != null ? t.ProjectId == criteria.ProjectId : t.AssigneeId == criteria.UserId)
                    .OrderBy(t => t.SortOrder)
                    .ThenBy(t => t.Id)
                    .ToList();
                return Task.FromResult((column.Take(criteria.MaxCards).ToList(), column.Count));
            }

            public Task<double?> GetFirstSortOrderAsync(WorkTaskStatus status, int excludedTaskId)
            {
                return Task.FromResult(Tasks
                    .Where(t => !t.IsDeleted && t.Status == status && t.Id != excludedTaskId)
                    .Min(t => (double?)t.SortOrder));
            }

            public Task<double?> GetNextSortOrderAsync(WorkTaskStatus status, double sortOrder, int excludedTaskId)
            {
                return Task.FromResult(Tasks
                    .Where(t => !t.IsDeleted && t.Status == status && t.Id != excludedTaskId && t.SortOrder > sortOrder)
                    .Min(t => (double?)t.SortOrder));
            }

            public Task<WorkTask?> GetByIdAsync(int id)
            {
                return Task.FromResult(Tasks.FirstOrDefault(t => t.Id == id && !t.IsDeleted));
            }

            public Task<WorkTask?> GetTrackedByIdAsync(int id)
            {
                return GetByIdAsync(id);
            }

            // Mới nhất trước; dòng ghi sau đứng trước dòng ghi trước khi cùng thời điểm
            public Task<(List<TaskHistory> Items, int TotalItems)> GetHistoriesAsync(int taskId, int page, int pageSize)
            {
                var all = Histories
                    .Select((history, index) => (history, index))
                    .Where(x => x.history.Task.Id == taskId)
                    .OrderByDescending(x => x.history.ChangedAt)
                    .ThenByDescending(x => x.index)
                    .Select(x => x.history)
                    .ToList();
                foreach (var history in all)
                {
                    history.User = _users.First(u => u.Id == history.UserId);
                }
                return Task.FromResult((all.Skip((page - 1) * pageSize).Take(pageSize).ToList(), all.Count));
            }

            public Task<List<AppUser>> GetUsersAsync(IReadOnlyCollection<int> ids)
            {
                return Task.FromResult(_users.Where(u => ids.Contains(u.Id)).ToList());
            }

            public Task<List<Project>> GetProjectsAsync(IReadOnlyCollection<int> ids)
            {
                return Task.FromResult(_projects.Where(p => ids.Contains(p.Id)).ToList());
            }

            public Task<(List<TaskComment> Items, int TotalItems)> GetCommentsAsync(int taskId, int page, int pageSize) =>
                throw new NotSupportedException();

            public Task<TaskComment?> GetCommentAsync(int taskId, int commentId) => throw new NotSupportedException();

            public void AddComment(TaskComment comment) => throw new NotSupportedException();

            public Task<HashSet<int>> GetAdminUserIdsAsync(IReadOnlyCollection<int> userIds) => throw new NotSupportedException();

            public Task<TaskWatcher?> GetWatcherAsync(int taskId, int userId)
            {
                return Task.FromResult(Tasks.FirstOrDefault(t => t.Id == taskId)?.Watchers.FirstOrDefault(w => w.UserId == userId));
            }

            public void AddWatcher(TaskWatcher watcher)
            {
                watcher.User = _users.First(u => u.Id == watcher.UserId);
                Tasks.First(t => t.Id == watcher.TaskId).Watchers.Add(watcher);
            }

            public void RemoveWatcher(TaskWatcher watcher)
            {
                Tasks.First(t => t.Id == watcher.TaskId).Watchers.Remove(watcher);
            }

            public Task<List<Label>> GetLabelsAsync(IReadOnlyCollection<int> ids) => Task.FromResult(new List<Label>());

            public void RemoveLabel(TaskLabel label)
            {
                Tasks.First(t => t.Id == label.TaskId).Labels.Remove(label);
            }

            public List<ChecklistItem> Checklist { get; } = new();

            public Task<List<ChecklistItem>> GetChecklistAsync(int taskId)
            {
                return Task.FromResult(Checklist.Where(c => c.TaskId == taskId).OrderBy(c => c.SortOrder).ThenBy(c => c.Id).ToList());
            }

            public Task<ChecklistItem?> GetChecklistItemAsync(int taskId, int itemId)
            {
                return Task.FromResult(Checklist.FirstOrDefault(c => c.Id == itemId && c.TaskId == taskId));
            }

            public void AddChecklistItem(ChecklistItem item)
            {
                item.Id = Checklist.Count == 0 ? 1 : Checklist.Max(c => c.Id) + 1;
                item.TaskId = item.Task.Id;
                Checklist.Add(item);
            }

            public void RemoveChecklistItem(ChecklistItem item)
            {
                Checklist.Remove(item);
            }

            public Task<AppUser?> GetUserAsync(int id)
            {
                return Task.FromResult(_users.FirstOrDefault(u => u.Id == id));
            }

            public Task<Project?> GetProjectAsync(int id)
            {
                return Task.FromResult(_projects.FirstOrDefault(p => p.Id == id));
            }

            public Task<bool> IsMeetingParticipantAsync(int meetingId, int userId)
            {
                return Task.FromResult(MeetingParticipants.Contains((meetingId, userId)));
            }

            public void Add(WorkTask task)
            {
                task.Id = Tasks.Count == 0 ? 1 : Tasks.Max(t => t.Id) + 1;
                task.RowVersion = RowVersion;
                Tasks.Add(task);
            }

            public void AddHistory(TaskHistory history)
            {
                Histories.Add(history);
            }

            // Giống EF: lưu xong thì các thuộc tính điều hướng được nối lại theo khóa ngoại
            public Task SaveChangesAsync()
            {
                foreach (var task in Tasks)
                {
                    Link(task);
                }
                return Task.CompletedTask;
            }

            private void Link(WorkTask task)
            {
                task.Assignee = _users.First(u => u.Id == task.AssigneeId);
                task.Assigner = _users.First(u => u.Id == task.AssignerId);
                task.Project = task.ProjectId == null ? null : _projects.First(p => p.Id == task.ProjectId);
            }
        }
    }
}
