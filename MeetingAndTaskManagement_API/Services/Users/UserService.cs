using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Repositories.Users;
using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Users
{
    public class UserService : IUserService
    {
        private readonly IUserRepository _userRepository;

        public UserService(IUserRepository userRepository)
        {
            _userRepository = userRepository;
        }

        // FR-USR-05: Member/Manager chỉ thấy người đang hoạt động và các trường rút gọn (SRS 3A)
        public async Task<PagedResultDTO<UserDTO>> GetListAsync(UserQueryDTO query, bool isAdmin)
        {
            var page = query.Page < 1 ? 1 : query.Page;
            var pageSize = query.PageSize < 1 ? UserQueryDTO.DefaultPageSize : Math.Min(query.PageSize, UserQueryDTO.MaxPageSize);

            var criteria = new UserSearchCriteria(
                query.Keyword,
                query.DepartmentId,
                string.IsNullOrWhiteSpace(query.Role) ? null : RoleParser.Parse(query.Role),
                isAdmin ? query.IsActive : true,
                ParseSortField(query.SortBy),
                ParseDescending(query.SortDir),
                page,
                pageSize,
                isAdmin ? query.MustChangePassword : null);

            var (items, totalItems) = await _userRepository.SearchAsync(criteria);
            return new PagedResultDTO<UserDTO>
            {
                Items = items.Select(x => ToDTO(x, isAdmin)).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                TotalPages = (int)Math.Ceiling(totalItems / (double)pageSize)
            };
        }

        // Không xem được thì 404 (SRS 3): với Member/Manager, người đã vô hiệu coi như không tồn tại
        public async Task<UserDTO> GetAsync(int id, bool isAdmin)
        {
            var row = await _userRepository.GetByIdAsync(id);
            if (row == null || (!isAdmin && !row.User.IsActive))
            {
                throw new AppException(ErrorCodes.NotFound);
            }
            return ToDTO(row, isAdmin);
        }

        private static UserDTO ToDTO(UserWithRole row, bool isAdmin)
        {
            var user = row.User;
            var dto = new UserDTO
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                Position = user.Position,
                DepartmentId = user.DepartmentId,
                DepartmentName = user.Department?.Name,
                HasAvatar = !string.IsNullOrEmpty(user.AvatarPath)
            };

            if (isAdmin)
            {
                dto.PhoneNumber = user.PhoneNumber;
                dto.Role = row.Role;
                dto.IsActive = user.IsActive;
                dto.MustChangePassword = user.MustChangePassword;
                dto.IsAnonymized = user.IsAnonymized;
                dto.CreatedAt = user.CreatedAt;
            }
            return dto;
        }

        private static UserSortField ParseSortField(string sortBy)
        {
            return sortBy?.ToLowerInvariant() switch
            {
                "fullname" => UserSortField.FullName,
                "email" => UserSortField.Email,
                "createdat" => UserSortField.CreatedAt,
                _ => throw new AppException(ErrorCodes.ValidationError, "sortBy phải là fullName, email hoặc createdAt")
            };
        }

        private static bool ParseDescending(string sortDir)
        {
            return sortDir?.ToLowerInvariant() switch
            {
                "asc" => false,
                "desc" => true,
                _ => throw new AppException(ErrorCodes.ValidationError, "sortDir phải là asc hoặc desc")
            };
        }
    }
}
