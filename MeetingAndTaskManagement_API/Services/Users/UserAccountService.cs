using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Users;
using MeetingAndTaskManagement_API.Services.Auth;
using MeetingAndTaskManagement_API.Services.Email;
using MeetingAndTaskManagement_API.Services.Files;
using MeetingAndTaskManagement_API.Services.System;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Identity;

namespace MeetingAndTaskManagement_API.Services.Users
{
    public class UserAccountService : IUserAccountService
    {
        private const string EntityType = "User";

        private readonly UserManager<AppUser> _userManager;
        private readonly IPasswordHasher<AppUser> _passwordHasher;
        private readonly IDepartmentRepository _departmentRepository;
        private readonly IUserRepository _userRepository;
        private readonly IUserService _userService;
        private readonly ISessionRevocationService _sessionRevocationService;
        private readonly IEmailService _emailService;
        private readonly IAvatarStorage _avatarStorage;
        private readonly IActivityLogService _activityLogService;
        private readonly ISystemSettingsService _settingsService;

        public UserAccountService(
            UserManager<AppUser> userManager,
            IPasswordHasher<AppUser> passwordHasher,
            IDepartmentRepository departmentRepository,
            IUserRepository userRepository,
            IUserService userService,
            ISessionRevocationService sessionRevocationService,
            IEmailService emailService,
            IAvatarStorage avatarStorage,
            IActivityLogService activityLogService,
            ISystemSettingsService settingsService)
        {
            _userManager = userManager;
            _passwordHasher = passwordHasher;
            _departmentRepository = departmentRepository;
            _userRepository = userRepository;
            _userService = userService;
            _sessionRevocationService = sessionRevocationService;
            _emailService = emailService;
            _avatarStorage = avatarStorage;
            _activityLogService = activityLogService;
            _settingsService = settingsService;
        }

        // FR-USR-01: mật khẩu tạm 16 ký tự, MustChangePassword = true
        public async Task<UserCreatedDTO> CreateAsync(CreateUserRequestDTO request)
        {
            var role = RoleParser.Parse(request.Role);
            await EnsureDepartmentValidAsync(request.DepartmentId, role);
            if (await _userManager.FindByEmailAsync(request.Email) != null)
            {
                throw new AppException(ErrorCodes.EmailExists);
            }

            var user = new AppUser
            {
                UserName = request.Email,
                Email = request.Email,
                FullName = request.FullName,
                PhoneNumber = request.PhoneNumber,
                Position = request.Position,
                DepartmentId = request.DepartmentId,
                IsActive = true,
                MustChangePassword = true,
                // FR-SYS-02: thời gian nhắc họp của tài khoản mới theo cấu hình mặc định; đổi cấu hình không ảnh hưởng người dùng đã có
                MeetingReminderMinutes = (await _settingsService.GetAsync()).DefaultReminderMinutes
            };
            // Mật khẩu do hệ thống sinh nên băm thẳng, không chạy bộ kiểm tra mật khẩu dành cho người nhập
            var temporaryPassword = TemporaryPasswordGenerator.Generate();
            user.PasswordHash = _passwordHasher.HashPassword(user, temporaryPassword);

            ThrowIfFailed(await _userManager.CreateAsync(user));

            var roleResult = await _userManager.AddToRoleAsync(user, role);
            if (!roleResult.Succeeded)
            {
                // Không để lại tài khoản không có vai trò (BR-AUTH-05)
                await _userManager.DeleteAsync(user);
                throw new InvalidOperationException($"Không gán được vai trò: {string.Join("; ", roleResult.Errors.Select(e => e.Description))}");
            }

            await _activityLogService.LogCurrentUserAsync(ActivityActions.UserCreated, EntityType, user.Id, $"Tạo tài khoản mới, vai trò {role}");

            // Gửi email lỗi thì tài khoản vẫn được tạo; Admin biết qua EmailSent và vẫn thấy mật khẩu tạm trong phản hồi
            var (subject, body) = AccountEmailTemplates.TemporaryPassword(user.FullName, request.Email, temporaryPassword);
            var emailSent = await _emailService.TrySendAsync(request.Email, subject, body);

            return new UserCreatedDTO
            {
                User = await _userService.GetAsync(user.Id, isAdmin: true),
                TemporaryPassword = temporaryPassword,
                EmailSent = emailSent
            };
        }

        // FR-USR-02: đổi email thì thu hồi mọi phiên của người đó (BR-AUTH-04)
        public async Task<UserDTO> UpdateAsync(int id, SaveUserRequestDTO request)
        {
            var user = await FindManageableAsync(id);
            var role = (await _userManager.GetRolesAsync(user)).Single();
            await EnsureDepartmentValidAsync(request.DepartmentId, role);

            var emailChanged = !string.Equals(user.Email, request.Email, StringComparison.OrdinalIgnoreCase);
            if (emailChanged)
            {
                var existing = await _userManager.FindByEmailAsync(request.Email);
                if (existing != null && existing.Id != id)
                {
                    throw new AppException(ErrorCodes.EmailExists);
                }
            }

            user.FullName = request.FullName;
            user.PhoneNumber = request.PhoneNumber;
            user.Position = request.Position;
            user.DepartmentId = request.DepartmentId;
            if (emailChanged)
            {
                user.Email = request.Email;
                user.UserName = request.Email;
            }
            ThrowIfFailed(await _userManager.UpdateAsync(user));

            if (emailChanged)
            {
                await _sessionRevocationService.RevokeAllAsync(user);
            }
            await _activityLogService.LogCurrentUserAsync(ActivityActions.UserUpdated, EntityType, id, emailChanged ? "Cập nhật thông tin tài khoản, có đổi email" : "Cập nhật thông tin tài khoản");

            return await _userService.GetAsync(id, isAdmin: true);
        }

        // FR-USR-03: không tự vô hiệu chính mình, không vô hiệu Admin hoạt động cuối cùng
        public async Task DeactivateAsync(int id, int currentUserId)
        {
            var user = await FindManageableAsync(id);
            if (id == currentUserId)
            {
                throw new AppException(ErrorCodes.Forbidden, "Không thể tự vô hiệu hóa tài khoản của mình");
            }
            if (!user.IsActive)
            {
                return;
            }
            if (await IsLastActiveAdminAsync(user))
            {
                throw new AppException(ErrorCodes.LastAdmin);
            }

            // FR-USR-03, BR-PRJ-03: không để dự án nào mất trưởng dự án đang hoạt động; dự án được chuyển giao qua UserTransferService (FR-USR-07)
            var soleLeadProjects = await _userRepository.GetProjectNamesWhereSoleActiveLeadAsync(id);
            if (soleLeadProjects.Count > 0)
            {
                throw new AppException(ErrorCodes.LastProjectLead,
                    $"Người này là trưởng dự án duy nhất của: {string.Join(", ", soleLeadProjects)}. Hãy chuyển giao hoặc chỉ định thêm trưởng dự án khác trước khi vô hiệu hóa");
            }

            user.IsActive = false;
            ThrowIfFailed(await _userManager.UpdateAsync(user));

            // BR-USR-02: vô hiệu người đang là trưởng phòng thì bỏ trống vị trí đó
            await VacateManagerPositionsAsync(id);
            await _sessionRevocationService.RevokeAllAsync(user);
            await _activityLogService.LogAsync(ActivityActions.UserDeactivated, currentUserId, EntityType, id, "Vô hiệu hóa tài khoản");
        }

        // FR-USR-12, BR-USR-06: xóa dữ liệu cá nhân, giữ bản ghi để dữ liệu nghiệp vụ vẫn trỏ về được
        public async Task AnonymizeAsync(int id, int currentUserId)
        {
            var user = await FindManageableAsync(id);
            if (id == currentUserId)
            {
                throw new AppException(ErrorCodes.Forbidden, "Không thể tự ẩn danh hóa tài khoản của mình");
            }
            if (user.IsActive)
            {
                throw new AppException(ErrorCodes.UserNotDeactivated);
            }

            var anonymousEmail = $"deleted-{id}@mtms.invalid";
            user.FullName = $"Người dùng đã xóa #{id}";
            user.Email = anonymousEmail;
            user.UserName = anonymousEmail;
            user.PhoneNumber = null;
            user.Position = null;
            var oldAvatarPath = user.AvatarPath;
            user.AvatarPath = null;
            user.PasswordHash = null;
            user.IsAnonymized = true;
            user.AnonymizedAt = DateTime.UtcNow;
            ThrowIfFailed(await _userManager.UpdateAsync(user));

            // BR-USR-06: xóa cả tệp ảnh đại diện trên ổ đĩa, sau khi dữ liệu đã được lưu thành công
            if (!string.IsNullOrEmpty(oldAvatarPath))
            {
                _avatarStorage.Delete(oldAvatarPath);
            }

            await VacateManagerPositionsAsync(id);
            await _sessionRevocationService.RevokeAllAsync(user);
            await _activityLogService.LogAsync(ActivityActions.UserAnonymized, currentUserId, EntityType, id, "Ẩn danh hóa tài khoản");
        }

        private async Task VacateManagerPositionsAsync(int userId)
        {
            var headedDepartments = await _departmentRepository.GetTrackedByManagerIdAsync(userId);
            if (headedDepartments.Count > 0)
            {
                headedDepartments.ForEach(d => d.ManagerId = null);
                await _departmentRepository.SaveChangesAsync();
            }
        }

        // FR-USR-03, BR-AUTH-02: kích hoạt lại cũng đặt lại bộ đếm sai mật khẩu và mở khóa
        public async Task ActivateAsync(int id)
        {
            var user = await FindManageableAsync(id);

            user.IsActive = true;
            user.AccessFailedCount = 0;
            user.LockoutEnd = null;
            ThrowIfFailed(await _userManager.UpdateAsync(user));
            await _activityLogService.LogCurrentUserAsync(ActivityActions.UserActivated, EntityType, id, "Kích hoạt lại tài khoản");
        }

        // FR-USR-04: mỗi người đúng một vai trò; đổi vai trò thì thu hồi mọi phiên
        public async Task<UserDTO> ChangeRoleAsync(int id, ChangeRoleRequestDTO request)
        {
            var user = await FindManageableAsync(id);
            var newRole = RoleParser.Parse(request.Role);
            var currentRole = (await _userManager.GetRolesAsync(user)).Single();
            if (currentRole == newRole)
            {
                return await _userService.GetAsync(id, isAdmin: true);
            }

            if (newRole != nameof(Role.Admin) && user.DepartmentId == null)
            {
                throw new AppException(ErrorCodes.DepartmentRequired);
            }
            if (await IsLastActiveAdminAsync(user))
            {
                throw new AppException(ErrorCodes.LastAdmin);
            }

            ThrowIfFailed(await _userManager.RemoveFromRoleAsync(user, currentRole));
            var addResult = await _userManager.AddToRoleAsync(user, newRole);
            if (!addResult.Succeeded)
            {
                // Trả lại vai trò cũ để không để người dùng không có vai trò (BR-AUTH-05)
                await _userManager.AddToRoleAsync(user, currentRole);
                throw new InvalidOperationException($"Không đổi được vai trò: {string.Join("; ", addResult.Errors.Select(e => e.Description))}");
            }

            await _sessionRevocationService.RevokeAllAsync(user);
            await _activityLogService.LogCurrentUserAsync(ActivityActions.RoleChanged, EntityType, id, $"Đổi vai trò từ {currentRole} sang {newRole}");
            return await _userService.GetAsync(id, isAdmin: true);
        }

        // FR-USR-06: sinh mật khẩu tạm như lúc tạo tài khoản, buộc đổi mật khẩu, thu hồi mọi phiên
        public async Task<TemporaryPasswordDTO> ResetPasswordAsync(int id)
        {
            var user = await FindManageableAsync(id);

            var temporaryPassword = TemporaryPasswordGenerator.Generate();
            user.PasswordHash = _passwordHasher.HashPassword(user, temporaryPassword);
            user.MustChangePassword = true;
            ThrowIfFailed(await _userManager.UpdateAsync(user));
            await _sessionRevocationService.RevokeAllAsync(user);
            await _activityLogService.LogCurrentUserAsync(ActivityActions.PasswordReset, EntityType, id, "Quản trị viên đặt mật khẩu tạm, người dùng phải đổi khi đăng nhập");

            var (subject, body) = AccountEmailTemplates.PasswordReset(user.FullName, user.Email ?? string.Empty, temporaryPassword);
            var emailSent = await _emailService.TrySendAsync(user.Email ?? string.Empty, subject, body);

            return new TemporaryPasswordDTO { TemporaryPassword = temporaryPassword, EmailSent = emailSent };
        }

        // Tài khoản đã ẩn danh hóa coi như không còn tồn tại
        private async Task<AppUser> FindManageableAsync(int id)
        {
            var user = await _userManager.FindByIdAsync(id.ToString());
            if (user == null || user.IsAnonymized)
            {
                throw new AppException(ErrorCodes.NotFound);
            }
            return user;
        }

        // BR-AUTH-05: hệ thống luôn có ít nhất một Admin đang hoạt động
        private async Task<bool> IsLastActiveAdminAsync(AppUser user)
        {
            if (!user.IsActive || !await _userManager.IsInRoleAsync(user, nameof(Role.Admin)))
            {
                return false;
            }
            var admins = await _userManager.GetUsersInRoleAsync(nameof(Role.Admin));
            return admins.Count(a => a.IsActive) <= 1;
        }

        // BR-USR-05: Member và Manager phải thuộc một phòng ban; Admin có thể không
        private async Task EnsureDepartmentValidAsync(int? departmentId, string role)
        {
            if (departmentId == null)
            {
                if (role != nameof(Role.Admin))
                {
                    throw new AppException(ErrorCodes.DepartmentRequired);
                }
                return;
            }

            if (await _departmentRepository.GetByIdAsync(departmentId.Value) == null)
            {
                throw new AppException(ErrorCodes.ValidationError, "Phòng ban không tồn tại");
            }
        }

        private static void ThrowIfFailed(IdentityResult result)
        {
            if (result.Succeeded)
            {
                return;
            }

            // Hai người cùng tạo một email cùng lúc: chỉ mục unique của Identity chặn người thứ hai
            var describer = new IdentityErrorDescriber();
            if (result.Errors.Any(e => e.Code == describer.DuplicateEmail(string.Empty).Code
                || e.Code == describer.DuplicateUserName(string.Empty).Code))
            {
                throw new AppException(ErrorCodes.EmailExists);
            }
            throw new AppException(ErrorCodes.ValidationError, string.Join("; ", result.Errors.Select(e => e.Description)));
        }
    }
}
