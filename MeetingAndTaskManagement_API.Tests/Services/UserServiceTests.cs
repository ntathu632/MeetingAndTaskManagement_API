using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Users;
using MeetingAndTaskManagement_API.Services.Users;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Tests.Services
{
    public class UserServiceTests
    {
        private static UserWithRole Row(int id, bool isActive = true, string role = "Member") => new(
            new AppUser
            {
                Id = id,
                FullName = $"Người {id}",
                Email = $"u{id}@x.vn",
                PhoneNumber = "0900000000",
                Position = "Chuyên viên",
                DepartmentId = 2,
                Department = new Department { Id = 2, Name = "Phòng Kỹ thuật" },
                IsActive = isActive,
                MustChangePassword = true
            },
            role);

        [Fact]
        public async Task GetList_ForMember_ForcesActiveOnlyAndHidesAdminFields()
        {
            var repository = new FakeUserRepository(new List<UserWithRole> { Row(1) });
            var service = new UserService(repository);

            var result = await service.GetListAsync(new UserQueryDTO { IsActive = false }, isAdmin: false);

            Assert.True(repository.LastCriteria!.IsActive);
            var user = Assert.Single(result.Items);
            Assert.Equal("Phòng Kỹ thuật", user.DepartmentName);
            Assert.Null(user.PhoneNumber);
            Assert.Null(user.Role);
            Assert.Null(user.IsActive);
            Assert.Null(user.MustChangePassword);
            Assert.Null(user.IsAnonymized);
            Assert.Null(user.CreatedAt);
        }

        [Fact]
        public async Task GetList_ForAdmin_KeepsIsActiveFilterAndReturnsAllFields()
        {
            var repository = new FakeUserRepository(new List<UserWithRole> { Row(1, isActive: false, role: "Manager") });
            var service = new UserService(repository);

            var result = await service.GetListAsync(new UserQueryDTO { IsActive = false }, isAdmin: true);

            Assert.False(repository.LastCriteria!.IsActive);
            var user = Assert.Single(result.Items);
            Assert.Equal("Manager", user.Role);
            Assert.Equal(false, user.IsActive);
            Assert.Equal("0900000000", user.PhoneNumber);
            Assert.Equal(true, user.MustChangePassword);
            Assert.Equal(false, user.IsAnonymized);
        }

        [Theory]
        [InlineData(0, 0, 1, 20)]
        [InlineData(-3, -5, 1, 20)]
        [InlineData(2, 500, 2, 100)]
        [InlineData(3, 50, 3, 50)]
        public async Task GetList_NormalizesPaging(int page, int pageSize, int expectedPage, int expectedPageSize)
        {
            var repository = new FakeUserRepository(new List<UserWithRole>(), totalItems: 205);
            var service = new UserService(repository);

            var result = await service.GetListAsync(new UserQueryDTO { Page = page, PageSize = pageSize }, isAdmin: true);

            Assert.Equal(expectedPage, repository.LastCriteria!.Page);
            Assert.Equal(expectedPageSize, repository.LastCriteria.PageSize);
            Assert.Equal(expectedPage, result.Page);
            Assert.Equal(expectedPageSize, result.PageSize);
            Assert.Equal(205, result.TotalItems);
            Assert.Equal((int)Math.Ceiling(205 / (double)expectedPageSize), result.TotalPages);
        }

        [Theory]
        [InlineData("fullName", "asc", UserSortField.FullName, false)]
        [InlineData("EMAIL", "DESC", UserSortField.Email, true)]
        [InlineData("createdAt", "desc", UserSortField.CreatedAt, true)]
        public async Task GetList_ParsesSortCaseInsensitively(string sortBy, string sortDir, UserSortField field, bool descending)
        {
            var repository = new FakeUserRepository(new List<UserWithRole>());
            var service = new UserService(repository);

            await service.GetListAsync(new UserQueryDTO { SortBy = sortBy, SortDir = sortDir }, isAdmin: true);

            Assert.Equal(field, repository.LastCriteria!.SortBy);
            Assert.Equal(descending, repository.LastCriteria.Descending);
        }

        [Theory]
        [InlineData("password", "asc", null)]
        [InlineData("fullName", "up", null)]
        [InlineData("fullName", "asc", "Boss")]
        public async Task GetList_RejectsInvalidSortOrRole(string sortBy, string sortDir, string? role)
        {
            var service = new UserService(new FakeUserRepository(new List<UserWithRole>()));

            var exception = await Assert.ThrowsAsync<AppException>(() =>
                service.GetListAsync(new UserQueryDTO { SortBy = sortBy, SortDir = sortDir, Role = role }, isAdmin: true));

            Assert.Equal(ErrorCodes.ValidationError, exception.Code);
        }

        [Fact]
        public async Task GetList_NormalizesRoleNameForRepository()
        {
            var repository = new FakeUserRepository(new List<UserWithRole>());
            var service = new UserService(repository);

            await service.GetListAsync(new UserQueryDTO { Role = "manager" }, isAdmin: true);

            Assert.Equal("Manager", repository.LastCriteria!.Role);
        }

        [Fact]
        public async Task Get_ReturnsFullDetailForAdmin_ButInactiveUserIsNotFoundForMember()
        {
            var service = new UserService(new FakeUserRepository(new List<UserWithRole> { Row(1), Row(2, isActive: false) }));

            var adminView = await service.GetAsync(2, isAdmin: true);
            Assert.Equal(false, adminView.IsActive);

            var exception = await Assert.ThrowsAsync<AppException>(() => service.GetAsync(2, isAdmin: false));
            Assert.Equal(ErrorCodes.NotFound, exception.Code);

            var memberView = await service.GetAsync(1, isAdmin: false);
            Assert.Null(memberView.Role);
        }

        [Fact]
        public async Task Get_ThrowsNotFoundForUnknownId()
        {
            var service = new UserService(new FakeUserRepository(new List<UserWithRole>()));

            var exception = await Assert.ThrowsAsync<AppException>(() => service.GetAsync(999, isAdmin: true));

            Assert.Equal(ErrorCodes.NotFound, exception.Code);
        }

        // Ghi lại tiêu chí service truyền xuống; việc lọc, sắp xếp thật do SQL đảm nhiệm nên được thử trên API chạy thật
        private class FakeUserRepository : IUserRepository
        {
            private readonly List<UserWithRole> _rows;
            private readonly int? _totalItems;

            public FakeUserRepository(List<UserWithRole> rows, int? totalItems = null)
            {
                _rows = rows;
                _totalItems = totalItems;
            }

            public UserSearchCriteria? LastCriteria { get; private set; }

            public Task<(List<UserWithRole> Items, int TotalItems)> SearchAsync(UserSearchCriteria criteria)
            {
                LastCriteria = criteria;
                return Task.FromResult((_rows, _totalItems ?? _rows.Count));
            }

            public Task<UserWithRole?> GetByIdAsync(int id) => Task.FromResult(_rows.FirstOrDefault(r => r.User.Id == id));

            public Task<List<string>> GetProjectNamesWhereSoleActiveLeadAsync(int userId) => Task.FromResult(new List<string>());
        }
    }
}
