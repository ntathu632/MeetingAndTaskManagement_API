using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Users;
using MeetingAndTaskManagement_API.Services.Users;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using MeetingAndTaskManagement_API.Tests.Services.System;

namespace MeetingAndTaskManagement_API.Tests.Services
{
    public class DepartmentServiceTests
    {
        // BGD (1) -> KT (2) -> KT-DEV (3); KD (4) độc lập; trưởng phòng KT là người dùng 10
        private static readonly AppUser Manager = new() { Id = 10, FullName = "Trưởng phòng KT" };

        private static List<Department> SampleDepartments() => new()
        {
            new Department { Id = 1, Code = "BGD", Name = "Ban Giám đốc" },
            new Department { Id = 2, Code = "KT", Name = "Phòng Kỹ thuật", ParentId = 1, ManagerId = 10, Manager = Manager },
            new Department { Id = 3, Code = "KT-DEV", Name = "Nhóm Phát triển", ParentId = 2 },
            new Department { Id = 4, Code = "KD", Name = "Phòng Kinh doanh" }
        };

        private static SaveDepartmentRequestDTO Request(string code = "NEW", int? parentId = null, int? managerId = null) => new()
        {
            Code = code,
            Name = "Phòng mới",
            ParentId = parentId,
            ManagerId = managerId
        };

        [Fact]
        public async Task GetTree_NestsChildrenUnderParentAndKeepsRoots()
        {
            var service = new DepartmentService(new FakeDepartmentRepository(SampleDepartments(), new()), new RecordingActivityLogService());

            var tree = await service.GetTreeAsync();

            Assert.Equal(new[] { "BGD", "KD" }, tree.Select(n => n.Code));
            var kt = Assert.Single(tree.Single(n => n.Code == "BGD").Children);
            Assert.Equal("KT", kt.Code);
            Assert.Equal("Trưởng phòng KT", kt.ManagerName);
            Assert.Equal("KT-DEV", Assert.Single(kt.Children).Code);
        }

        [Fact]
        public async Task GetTree_TreatsDepartmentWhoseParentIsMissingAsRoot()
        {
            var departments = new List<Department>
            {
                new() { Id = 5, Code = "MO-COI", Name = "Mồ côi", ParentId = 99 }
            };
            var service = new DepartmentService(new FakeDepartmentRepository(departments, new()), new RecordingActivityLogService());

            var tree = await service.GetTreeAsync();

            Assert.Equal("MO-COI", Assert.Single(tree).Code);
        }

        [Fact]
        public async Task Get_ReturnsParentName_AndThrowsNotFoundForUnknownId()
        {
            var service = new DepartmentService(new FakeDepartmentRepository(SampleDepartments(), new()), new RecordingActivityLogService());

            var department = await service.GetAsync(2);
            Assert.Equal("Ban Giám đốc", department.ParentName);

            var exception = await Assert.ThrowsAsync<AppException>(() => service.GetAsync(999));
            Assert.Equal(ErrorCodes.NotFound, exception.Code);
        }

        [Fact]
        public async Task GetMembers_HidesInactiveUsersUnlessAdmin()
        {
            var members = new List<AppUser>
            {
                new() { Id = 1, FullName = "Đang hoạt động", DepartmentId = 2, IsActive = true, Email = "a@x.vn" },
                new() { Id = 2, FullName = "Đã vô hiệu", DepartmentId = 2, IsActive = false, Email = "b@x.vn" }
            };
            var service = new DepartmentService(new FakeDepartmentRepository(SampleDepartments(), members), new RecordingActivityLogService());

            var forMember = await service.GetMembersAsync(2, isAdmin: false);
            var forAdmin = await service.GetMembersAsync(2, isAdmin: true);

            Assert.Equal(new[] { 1 }, forMember.Select(m => m.Id));
            Assert.Equal(new[] { 1, 2 }, forAdmin.Select(m => m.Id));
        }

        [Fact]
        public async Task GetMembers_ThrowsNotFoundForUnknownDepartment()
        {
            var service = new DepartmentService(new FakeDepartmentRepository(SampleDepartments(), new()), new RecordingActivityLogService());

            var exception = await Assert.ThrowsAsync<AppException>(() => service.GetMembersAsync(999, isAdmin: true));
            Assert.Equal(ErrorCodes.NotFound, exception.Code);
        }

        [Fact]
        public async Task GetManagedDepartmentIds_IncludesDescendantsOfManagedDepartment()
        {
            var service = new DepartmentService(new FakeDepartmentRepository(SampleDepartments(), new()), new RecordingActivityLogService());

            Assert.Equal(new[] { 2, 3 }, await service.GetManagedDepartmentIdsAsync(10));
            Assert.Empty(await service.GetManagedDepartmentIdsAsync(77));
        }

        [Fact]
        public async Task Create_SavesDepartmentAndReturnsIt()
        {
            var repository = new FakeDepartmentRepository(SampleDepartments(), new());
            var service = new DepartmentService(repository, new RecordingActivityLogService());

            var created = await service.CreateAsync(Request("NEW", parentId: 2));

            Assert.Equal("NEW", created.Code);
            Assert.Equal("Phòng Kỹ thuật", created.ParentName);
            Assert.Equal(1, repository.SaveCount);
        }

        [Fact]
        public async Task Create_RejectsExistingCode()
        {
            var service = new DepartmentService(new FakeDepartmentRepository(SampleDepartments(), new()), new RecordingActivityLogService());

            var exception = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(Request("KT")));

            Assert.Equal(ErrorCodes.DepartmentCodeExists, exception.Code);
        }

        [Fact]
        public async Task Create_RejectsUnknownParent()
        {
            var service = new DepartmentService(new FakeDepartmentRepository(SampleDepartments(), new()), new RecordingActivityLogService());

            var exception = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(Request(parentId: 999)));

            Assert.Equal(ErrorCodes.InvalidParentDepartment, exception.Code);
        }

        [Fact]
        public async Task Create_RejectsInactiveManager_WithUserIds()
        {
            var users = new List<AppUser> { new() { Id = 20, FullName = "Đã nghỉ", IsActive = false } };
            var service = new DepartmentService(new FakeDepartmentRepository(SampleDepartments(), users), new RecordingActivityLogService());

            var exception = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(Request(managerId: 20)));

            Assert.Equal(ErrorCodes.UserInactive, exception.Code);
            Assert.Equal(new[] { 20 }, (int[])exception.Extensions["userIds"]!);
        }

        [Fact]
        public async Task Create_RejectsUnknownManager()
        {
            var service = new DepartmentService(new FakeDepartmentRepository(SampleDepartments(), new()), new RecordingActivityLogService());

            var exception = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(Request(managerId: 404)));

            Assert.Equal(ErrorCodes.ValidationError, exception.Code);
        }

        [Theory]
        [InlineData(2)] // chính nó
        [InlineData(3)] // phòng ban con
        public async Task Update_RejectsSelfOrDescendantAsParent(int parentId)
        {
            var service = new DepartmentService(new FakeDepartmentRepository(SampleDepartments(), new()), new RecordingActivityLogService());

            var exception = await Assert.ThrowsAsync<AppException>(() => service.UpdateAsync(2, Request("KT", parentId: parentId)));

            Assert.Equal(ErrorCodes.InvalidParentDepartment, exception.Code);
        }

        [Fact]
        public async Task Update_AllowsKeepingOwnCodeAndChangesFields()
        {
            var service = new DepartmentService(new FakeDepartmentRepository(SampleDepartments(), new()), new RecordingActivityLogService());

            var updated = await service.UpdateAsync(2, Request("KT", parentId: 4));

            Assert.Equal("Phòng mới", updated.Name);
            Assert.Equal(4, updated.ParentId);
        }

        [Fact]
        public async Task Update_ThrowsNotFoundForUnknownId()
        {
            var service = new DepartmentService(new FakeDepartmentRepository(SampleDepartments(), new()), new RecordingActivityLogService());

            var exception = await Assert.ThrowsAsync<AppException>(() => service.UpdateAsync(999, Request()));

            Assert.Equal(ErrorCodes.NotFound, exception.Code);
        }

        [Fact]
        public async Task Delete_RejectsDepartmentWithChildren()
        {
            var service = new DepartmentService(new FakeDepartmentRepository(SampleDepartments(), new()), new RecordingActivityLogService());

            var exception = await Assert.ThrowsAsync<AppException>(() => service.DeleteAsync(2));

            Assert.Equal(ErrorCodes.DepartmentNotEmpty, exception.Code);
        }

        [Fact]
        public async Task Delete_RejectsDepartmentWithActiveMembers_ButIgnoresInactiveOnes()
        {
            var users = new List<AppUser> { new() { Id = 1, FullName = "Đang làm", DepartmentId = 4, IsActive = true } };
            var departments = SampleDepartments();
            var service = new DepartmentService(new FakeDepartmentRepository(departments, users), new RecordingActivityLogService());

            var exception = await Assert.ThrowsAsync<AppException>(() => service.DeleteAsync(4));
            Assert.Equal(ErrorCodes.DepartmentNotEmpty, exception.Code);

            users[0].IsActive = false;
            await service.DeleteAsync(4);

            Assert.True(departments.Single(d => d.Id == 4).IsDeleted);
        }

        [Fact]
        public async Task Delete_ThrowsNotFoundForUnknownId()
        {
            var service = new DepartmentService(new FakeDepartmentRepository(SampleDepartments(), new()), new RecordingActivityLogService());

            var exception = await Assert.ThrowsAsync<AppException>(() => service.DeleteAsync(999));

            Assert.Equal(ErrorCodes.NotFound, exception.Code);
        }

        // "users" vừa là thành viên các phòng ban vừa là danh sách người dùng để tra trưởng phòng
        [Fact]
        public async Task Create_WritesActivityLog()
        {
            var activityLog = new RecordingActivityLogService();
            var service = new DepartmentService(new FakeDepartmentRepository(SampleDepartments(), new()), activityLog);

            var created = await service.CreateAsync(new SaveDepartmentRequestDTO { Code = "KHO", Name = "Phòng Kế hoạch" });

            var entry = Assert.Single(activityLog.Entries);
            Assert.Equal(ActivityActions.DepartmentCreated, entry.Action);
            Assert.Equal("Department", entry.EntityType);
            Assert.Equal(created.Id, entry.EntityId);
        }

        private class FakeDepartmentRepository : IDepartmentRepository
        {
            private readonly List<Department> _departments;
            private readonly List<AppUser> _users;

            public FakeDepartmentRepository(List<Department> departments, List<AppUser> users)
            {
                _departments = departments;
                _users = users;
            }

            public int SaveCount { get; private set; }

            // Giống bộ lọc xóa mềm của DbContext
            private IEnumerable<Department> Live => _departments.Where(d => !d.IsDeleted);

            public Task<List<Department>> GetAllAsync() => Task.FromResult(Live.ToList());
            public Task<List<Department>> GetAllWithManagersAsync() => Task.FromResult(Live.ToList());

            public Task<Department?> GetByIdAsync(int id)
            {
                var department = Live.FirstOrDefault(d => d.Id == id);
                if (department != null)
                {
                    department.Parent = Live.FirstOrDefault(d => d.Id == department.ParentId);
                }
                return Task.FromResult(department);
            }

            public Task<Department?> GetTrackedByIdAsync(int id) => Task.FromResult(Live.FirstOrDefault(d => d.Id == id));

            public Task<List<Department>> GetTrackedByManagerIdAsync(int userId) =>
                Task.FromResult(Live.Where(d => d.ManagerId == userId).ToList());

            public Task<List<AppUser>> GetMembersAsync(int departmentId, bool includeInactive) =>
                Task.FromResult(_users.Where(u => u.DepartmentId == departmentId && (includeInactive || u.IsActive)).ToList());

            public Task<bool> CodeExistsAsync(string code, int? excludeId) =>
                Task.FromResult(Live.Any(d => d.Code == code && d.Id != excludeId));

            public Task<bool> HasChildrenAsync(int id) => Task.FromResult(Live.Any(d => d.ParentId == id));

            public Task<bool> HasActiveMembersAsync(int id) =>
                Task.FromResult(_users.Any(u => u.DepartmentId == id && u.IsActive));

            public Task<AppUser?> GetUserAsync(int userId) => Task.FromResult(_users.FirstOrDefault(u => u.Id == userId));

            public void Add(Department department)
            {
                department.Id = _departments.Max(d => d.Id) + 1;
                _departments.Add(department);
            }

            public Task SaveChangesAsync()
            {
                SaveCount++;
                return Task.CompletedTask;
            }
        }
    }
}
