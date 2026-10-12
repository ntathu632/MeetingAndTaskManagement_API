using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.System;
using MeetingAndTaskManagement_API.Services.System;
using MeetingAndTaskManagement_Contracts.DTO.System;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace MeetingAndTaskManagement_API.Tests.Services.System
{
    public class ActivityLogServiceTests
    {
        private static ActivityLogService NewService(FakeActivityLogRepository repository) =>
            new(repository, new HttpContextAccessor(), TimeProvider.System, NullLogger<ActivityLogService>.Instance);

        private static ActivityLog NewLog(long id, string action, int? userId, DateTime createdAtUtc, bool adminOverride = false, AppUser? user = null) => new()
        {
            Id = id,
            Action = action,
            UserId = userId,
            User = user,
            IsAdminOverride = adminOverride,
            CreatedAt = createdAtUtc
        };

        private static async Task AssertErrorAsync(string code, Func<Task> action)
        {
            var exception = await Assert.ThrowsAsync<AppException>(action);
            Assert.Equal(code, exception.Code);
        }

        [Fact]
        public async Task Log_StoresEntryWithUtcTimeAndOverrideFlag()
        {
            var repository = new FakeActivityLogRepository();
            var service = NewService(repository);

            await service.LogAsync(ActivityActions.ProjectCreated, 7, "Project", 3, "Tạo dự án", isAdminOverride: true);

            var log = Assert.Single(repository.Logs);
            Assert.Equal(ActivityActions.ProjectCreated, log.Action);
            Assert.Equal(7, log.UserId);
            Assert.Equal("Project", log.EntityType);
            Assert.Equal(3, log.EntityId);
            Assert.True(log.IsAdminOverride);
            Assert.True(log.CreatedAt > DateTime.UtcNow.AddMinutes(-1));
        }

        [Fact]
        public async Task Log_WhenSavingFails_DoesNotThrow()
        {
            var repository = new FakeActivityLogRepository { FailOnSave = true };
            var service = NewService(repository);

            await service.LogAsync(ActivityActions.Login, 1);

            Assert.Empty(repository.Logs);
        }

        [Fact]
        public async Task GetList_FiltersByUserActionAndOverrideFlag()
        {
            var repository = new FakeActivityLogRepository();
            var now = new DateTime(2026, 10, 11, 3, 0, 0, DateTimeKind.Utc);
            repository.Logs.Add(NewLog(1, ActivityActions.Login, 1, now));
            repository.Logs.Add(NewLog(2, ActivityActions.ProjectStatusChanged, 2, now, adminOverride: true));
            repository.Logs.Add(NewLog(3, ActivityActions.ProjectStatusChanged, 2, now));
            var service = NewService(repository);

            var byUser = await service.GetListAsync(new ActivityLogQueryDTO { UserId = 2 });
            var byAction = await service.GetListAsync(new ActivityLogQueryDTO { Action = ActivityActions.Login });
            var overrides = await service.GetListAsync(new ActivityLogQueryDTO { AdminOverride = true });

            Assert.Equal(2, byUser.TotalItems);
            Assert.Equal(1, Assert.Single(byAction.Items).Id);
            Assert.Equal(2, Assert.Single(overrides.Items).Id);
        }

        [Fact]
        public async Task GetList_DateFilterFollowsVietnamTime()
        {
            var repository = new FakeActivityLogRepository();
            // 23:30 ngày 11/10 và 00:30 ngày 12/10 theo giờ Việt Nam
            repository.Logs.Add(NewLog(1, ActivityActions.Login, 1, new DateTime(2026, 10, 11, 16, 30, 0, DateTimeKind.Utc)));
            repository.Logs.Add(NewLog(2, ActivityActions.Login, 1, new DateTime(2026, 10, 11, 17, 30, 0, DateTimeKind.Utc)));
            var service = NewService(repository);

            var onEleventh = await service.GetListAsync(new ActivityLogQueryDTO { From = new DateOnly(2026, 10, 11), To = new DateOnly(2026, 10, 11) });
            var fromTwelfth = await service.GetListAsync(new ActivityLogQueryDTO { From = new DateOnly(2026, 10, 12) });

            Assert.Equal(1, Assert.Single(onEleventh.Items).Id);
            Assert.Equal(2, Assert.Single(fromTwelfth.Items).Id);
        }

        [Fact]
        public async Task GetList_ReturnsNewestFirst_AndNamesUsers()
        {
            var repository = new FakeActivityLogRepository();
            var older = new DateTime(2026, 10, 11, 1, 0, 0, DateTimeKind.Utc);
            repository.Logs.Add(NewLog(1, ActivityActions.Login, 1, older, user: new AppUser { Id = 1, FullName = "Trần Minh Khoa", IsActive = true }));
            repository.Logs.Add(NewLog(2, ActivityActions.Login, 2, older.AddHours(1), user: new AppUser { Id = 2, FullName = "Lê Thị Hồng Nhung", IsActive = false }));
            repository.Logs.Add(NewLog(3, ActivityActions.Login, 3, older.AddHours(2), user: new AppUser { Id = 3, FullName = "Phạm Quốc Bảo", IsActive = false, IsAnonymized = true }));
            repository.Logs.Add(NewLog(4, ActivityActions.LoginFailed, null, older.AddHours(3)));
            var service = NewService(repository);

            var result = await service.GetListAsync(new ActivityLogQueryDTO());

            Assert.Equal(new long[] { 4, 3, 2, 1 }, result.Items.Select(i => i.Id));
            Assert.Null(result.Items[0].UserName);
            Assert.Equal("Người dùng đã xóa", result.Items[1].UserName);
            Assert.Equal("Lê Thị Hồng Nhung (đã vô hiệu)", result.Items[2].UserName);
            Assert.Equal("Trần Minh Khoa", result.Items[3].UserName);
        }

        [Fact]
        public async Task GetList_UnknownAction_Throws()
        {
            var service = NewService(new FakeActivityLogRepository());

            await AssertErrorAsync(ErrorCodes.ValidationError, () => service.GetListAsync(new ActivityLogQueryDTO { Action = "DO_SOMETHING" }));
        }

        [Fact]
        public async Task GetList_ToBeforeFrom_Throws()
        {
            var service = NewService(new FakeActivityLogRepository());

            await AssertErrorAsync(ErrorCodes.ValidationError,
                () => service.GetListAsync(new ActivityLogQueryDTO { From = new DateOnly(2026, 10, 12), To = new DateOnly(2026, 10, 11) }));
        }

        [Fact]
        public async Task GetList_CapsPageSizeAtOneHundred()
        {
            var service = NewService(new FakeActivityLogRepository());

            var result = await service.GetListAsync(new ActivityLogQueryDTO { PageSize = 1000 });

            Assert.Equal(ActivityLogQueryDTO.MaxPageSize, result.PageSize);
        }

        private class FakeActivityLogRepository : IActivityLogRepository
        {
            private readonly List<ActivityLog> _pending = new();

            public List<ActivityLog> Logs { get; } = new();
            public bool FailOnSave { get; set; }

            public Task<List<ActivityDailyCount>> GetDailyCountsAsync(DateTime fromUtc, DateTime toUtc)
            {
                throw new NotSupportedException();
            }

            public Task<(List<UserActivitySummary> Items, int TotalItems)> GetUserSummariesAsync(int page, int pageSize)
            {
                throw new NotSupportedException();
            }

            public Task<(List<ActivityLog> Items, int TotalItems)> SearchAsync(ActivityLogSearchCriteria criteria)
            {
                var query = Logs.AsEnumerable();
                if (criteria.UserId != null)
                {
                    query = query.Where(l => l.UserId == criteria.UserId);
                }
                if (!string.IsNullOrEmpty(criteria.Action))
                {
                    query = query.Where(l => l.Action == criteria.Action);
                }
                if (criteria.AdminOverride != null)
                {
                    query = query.Where(l => l.IsAdminOverride == criteria.AdminOverride);
                }
                if (criteria.From != null)
                {
                    query = query.Where(l => l.CreatedAt >= criteria.From);
                }
                if (criteria.To != null)
                {
                    query = query.Where(l => l.CreatedAt < criteria.To);
                }

                var filtered = query.OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.Id).ToList();
                var items = filtered.Skip((criteria.Page - 1) * criteria.PageSize).Take(criteria.PageSize).ToList();
                return Task.FromResult((items, filtered.Count));
            }

            public void Add(ActivityLog log)
            {
                _pending.Add(log);
            }

            public Task SaveChangesAsync()
            {
                if (FailOnSave)
                {
                    _pending.Clear();
                    throw new InvalidOperationException("Không lưu được");
                }

                Logs.AddRange(_pending);
                _pending.Clear();
                return Task.CompletedTask;
            }
        }
    }
}
