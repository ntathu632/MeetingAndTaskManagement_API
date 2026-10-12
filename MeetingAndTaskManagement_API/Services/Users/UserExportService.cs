using MeetingAndTaskManagement_API.Repositories.Users;
using MeetingAndTaskManagement_Contracts.DTO.Users;

namespace MeetingAndTaskManagement_API.Services.Users
{
    public interface IUserExportService
    {
        // Xuất người dùng khớp bộ lọc ra Excel, mỗi phòng ban một sheet (chỉ Admin, kiểm ở Controller)
        Task<byte[]> ExportAsync(UserQueryDTO query);
    }

    public class UserExportService : IUserExportService
    {
        private readonly IUserService _userService;
        private readonly IDepartmentRepository _departmentRepository;
        private readonly TimeProvider _timeProvider;

        public UserExportService(IUserService userService, IDepartmentRepository departmentRepository, TimeProvider timeProvider)
        {
            _userService = userService;
            _departmentRepository = departmentRepository;
            _timeProvider = timeProvider;
        }

        public async Task<byte[]> ExportAsync(UserQueryDTO query)
        {
            // Lấy hết các trang khớp bộ lọc, theo họ tên
            var users = new List<UserDTO>();
            var page = 1;
            int totalPages;
            do
            {
                var result = await _userService.GetListAsync(new UserQueryDTO
                {
                    Keyword = query.Keyword,
                    DepartmentId = query.DepartmentId,
                    Role = query.Role,
                    IsActive = query.IsActive,
                    SortBy = "fullName",
                    SortDir = "asc",
                    Page = page,
                    PageSize = UserQueryDTO.MaxPageSize
                }, isAdmin: true);
                users.AddRange(result.Items);
                totalPages = result.TotalPages;
                page++;
            }
            while (page <= totalPages);

            var departments = (await _departmentRepository.GetAllAsync())
                .OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(d => new UserExcelWriter.DepartmentInfo(d.Id, d.Name))
                .ToList();

            return UserExcelWriter.Write(users, departments, query.DepartmentId, _timeProvider.GetUtcNow().UtcDateTime);
        }
    }
}
