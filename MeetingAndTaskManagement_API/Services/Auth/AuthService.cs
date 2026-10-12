using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Options;
using MeetingAndTaskManagement_API.Repositories.Auth;
using MeetingAndTaskManagement_API.Services.Email;
using MeetingAndTaskManagement_API.Services.System;
using MeetingAndTaskManagement_API.Services.Users;
using MeetingAndTaskManagement_Contracts.DTO.Auth;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MeetingAndTaskManagement_API.Services.Auth
{
    public class AuthService : IAuthService
    {
        private const string EntityType = "User";

        // FR-AUTH-04: liên kết đặt lại mật khẩu hết hạn sau 30 phút
        public const int ResetTokenLifetimeMinutes = 30;

        // BR-AUTH-03, BR-AUTH-08
        private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(7);
        private static readonly TimeSpan RotationGracePeriod = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(8);
        private static readonly TimeSpan PersistentSessionLifetime = TimeSpan.FromDays(14);

        // BR-AUTH-07: băm sẵn một mật khẩu giả để email không tồn tại vẫn tốn thời gian kiểm tra như email có thật
        private static readonly Lazy<string> DummyPasswordHash =
            new(() => new PasswordHasher<AppUser>().HashPassword(new AppUser(), Guid.NewGuid().ToString()));

        private readonly UserManager<AppUser> _userManager;
        private readonly IPasswordHasher<AppUser> _passwordHasher;
        private readonly IRefreshTokenRepository _refreshTokenRepository;
        private readonly ITokenService _tokenService;
        private readonly IUserAuthStateService _userAuthStateService;
        private readonly IDepartmentService _departmentService;
        private readonly IActivityLogService _activityLogService;
        private readonly IEmailQueue _emailQueue;
        private readonly ISessionRevocationService _sessionRevocationService;
        private readonly WebOptions _webOptions;

        public AuthService(
            UserManager<AppUser> userManager,
            IPasswordHasher<AppUser> passwordHasher,
            IRefreshTokenRepository refreshTokenRepository,
            ITokenService tokenService,
            IUserAuthStateService userAuthStateService,
            IDepartmentService departmentService,
            IActivityLogService activityLogService,
            IEmailQueue emailQueue,
            ISessionRevocationService sessionRevocationService,
            IOptions<WebOptions> webOptions)
        {
            _userManager = userManager;
            _passwordHasher = passwordHasher;
            _refreshTokenRepository = refreshTokenRepository;
            _tokenService = tokenService;
            _userAuthStateService = userAuthStateService;
            _departmentService = departmentService;
            _activityLogService = activityLogService;
            _emailQueue = emailQueue;
            _sessionRevocationService = sessionRevocationService;
            _webOptions = webOptions.Value;
        }

        public async Task<AuthTokenDTO> LoginAsync(LoginRequestDTO request, string? ipAddress)
        {
            var user = await _userManager.FindByEmailAsync(request.Email);
            if (user == null || user.IsAnonymized)
            {
                _passwordHasher.VerifyHashedPassword(new AppUser(), DummyPasswordHash.Value, request.Password);
                await _activityLogService.LogAsync(ActivityActions.LoginFailed, null, detail: "Email không tồn tại");
                throw new AppException(ErrorCodes.InvalidCredentials);
            }

            var isLockedOut = await _userManager.IsLockedOutAsync(user);
            if (!await _userManager.CheckPasswordAsync(user, request.Password))
            {
                // BR-AUTH-02: đang bị khóa thì không tăng bộ đếm; chỉ đếm tài khoản đang hoạt động (UC-01 3a)
                if (!isLockedOut && user.IsActive)
                {
                    await _userManager.AccessFailedAsync(user);
                }
                await _activityLogService.LogAsync(ActivityActions.LoginFailed, user.Id, EntityType, user.Id, "Sai mật khẩu");
                throw new AppException(ErrorCodes.InvalidCredentials);
            }

            // BR-AUTH-07: chỉ báo trạng thái tài khoản khi mật khẩu đúng
            if (isLockedOut)
            {
                await _activityLogService.LogAsync(ActivityActions.LoginFailed, user.Id, EntityType, user.Id, "Tài khoản đang bị khóa");
                throw new AppException(ErrorCodes.AccountLocked, extensions: new Dictionary<string, object?>
                {
                    ["lockoutEnd"] = user.LockoutEnd?.UtcDateTime
                });
            }
            if (!user.IsActive)
            {
                await _activityLogService.LogAsync(ActivityActions.LoginFailed, user.Id, EntityType, user.Id, "Tài khoản đã bị vô hiệu");
                throw new AppException(ErrorCodes.AccountDisabled);
            }

            await _userManager.ResetAccessFailedCountAsync(user);

            var now = DateTime.UtcNow;
            var sessionLifetime = request.RememberMe ? PersistentSessionLifetime : SessionLifetime;
            var result = await IssueTokensAsync(user, Guid.NewGuid(), request.RememberMe, now.Add(sessionLifetime), ipAddress, now);
            await _refreshTokenRepository.SaveChangesAsync();
            await _activityLogService.LogAsync(ActivityActions.Login, user.Id, EntityType, user.Id);
            return result;
        }

        public async Task<AuthTokenDTO> RefreshAsync(RefreshTokenRequestDTO request, string? ipAddress)
        {
            var tokenHash = _tokenService.HashRefreshToken(request.RefreshToken);
            var currentToken = await _refreshTokenRepository.GetByTokenHashAsync(tokenHash);
            if (currentToken?.User == null)
            {
                throw new AppException(ErrorCodes.InvalidRefreshToken);
            }

            var now = DateTime.UtcNow;
            var isInGracePeriod = currentToken.RevokedReason == RefreshTokenRevokedReason.Rotated
                && now - currentToken.RevokedAt <= RotationGracePeriod;

            if (currentToken.RevokedAt != null && !isInGracePeriod)
            {
                // BR-AUTH-03: chỉ token đã xoay vòng bị dùng lại mới là dấu hiệu bị đánh cắp
                if (currentToken.RevokedReason == RefreshTokenRevokedReason.Rotated)
                {
                    Revoke(
                        await _refreshTokenRepository.GetActiveByUserIdAsync(currentToken.UserId),
                        RefreshTokenRevokedReason.ReuseDetected,
                        now);
                    await _refreshTokenRepository.SaveChangesAsync();
                }
                throw new AppException(ErrorCodes.InvalidRefreshToken);
            }

            if (now >= currentToken.SessionExpiresAt)
            {
                throw new AppException(ErrorCodes.SessionExpired);
            }
            if (now >= currentToken.ExpiresAt)
            {
                throw new AppException(ErrorCodes.InvalidRefreshToken);
            }

            var result = await IssueTokensAsync(
                currentToken.User,
                currentToken.SessionId,
                currentToken.IsPersistent,
                currentToken.SessionExpiresAt,
                ipAddress,
                now);

            // Trong thời gian ân hạn token cũ đã bị thay rồi, chỉ cấp thêm cặp mới
            if (!isInGracePeriod)
            {
                currentToken.RevokedAt = now;
                currentToken.RevokedReason = RefreshTokenRevokedReason.Rotated;
                currentToken.ReplacedByTokenHash = _tokenService.HashRefreshToken(result.RefreshToken);
            }
            await _refreshTokenRepository.SaveChangesAsync();
            return result;
        }

        public async Task LogoutAsync(Guid sessionId)
        {
            Revoke(
                await _refreshTokenRepository.GetActiveBySessionIdAsync(sessionId),
                RefreshTokenRevokedReason.Logout,
                DateTime.UtcNow);
            await _refreshTokenRepository.SaveChangesAsync();
            await _activityLogService.LogCurrentUserAsync(ActivityActions.Logout);
        }

        public async Task<CurrentUserDTO> GetCurrentUserAsync(int userId, Guid sessionId)
        {
            var user = await _userManager.Users
                .Include(u => u.Department)
                .FirstOrDefaultAsync(u => u.Id == userId)
                ?? throw new AppException(ErrorCodes.Unauthorized);

            return new CurrentUserDTO
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                Role = (await _userManager.GetRolesAsync(user)).Single(),
                DepartmentId = user.DepartmentId,
                DepartmentName = user.Department?.Name,
                ManagedDepartmentIds = await _departmentService.GetManagedDepartmentIdsAsync(user.Id),
                MustChangePassword = user.MustChangePassword,
                SessionExpiresAt = await _refreshTokenRepository.GetSessionExpiresAtAsync(sessionId)
            };
        }

        // FR-AUTH-05, BR-AUTH-04: đổi security stamp, thu hồi mọi phiên trừ phiên hiện tại
        public async Task ChangePasswordAsync(int userId, Guid sessionId, ChangePasswordRequestDTO request)
        {
            var user = await _userManager.FindByIdAsync(userId.ToString())
                ?? throw new AppException(ErrorCodes.Unauthorized);

            // ChangePasswordAsync tự kiểm tra mật khẩu hiện tại, chạy PasswordPolicyValidator và đổi security stamp
            user.MustChangePassword = false;
            var result = await _userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
            if (!result.Succeeded)
            {
                var describer = new IdentityErrorDescriber();
                if (result.Errors.Any(e => e.Code == describer.PasswordMismatch().Code))
                {
                    throw new AppException(ErrorCodes.InvalidCurrentPassword);
                }
                throw new AppException(
                    ErrorCodes.WeakPassword,
                    string.Join("; ", result.Errors.Select(e => e.Description)));
            }

            var otherSessionTokens = (await _refreshTokenRepository.GetActiveByUserIdAsync(userId))
                .Where(t => t.SessionId != sessionId);
            Revoke(otherSessionTokens, RefreshTokenRevokedReason.SessionRevoked, DateTime.UtcNow);
            await _refreshTokenRepository.SaveChangesAsync();

            _userAuthStateService.Invalidate(userId);
            await _activityLogService.LogAsync(ActivityActions.PasswordChanged, userId, EntityType, userId, "Tự đổi mật khẩu");
        }

        // FR-AUTH-04: không tiết lộ email có tồn tại hay không; tài khoản bị vô hiệu hoặc đã ẩn danh hóa không nhận email
        public async Task ForgotPasswordAsync(ForgotPasswordRequestDTO request)
        {
            var user = await _userManager.FindByEmailAsync(request.Email);
            if (user == null || user.IsAnonymized || !user.IsActive || string.IsNullOrWhiteSpace(user.Email))
            {
                return;
            }

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var link = $"{_webOptions.BaseUrl.TrimEnd('/')}/Account/ResetPassword?email={Uri.EscapeDataString(user.Email)}&token={Uri.EscapeDataString(token)}";
            var (subject, body) = AccountEmailTemplates.PasswordResetLink(user.FullName, link, ResetTokenLifetimeMinutes);
            await _emailQueue.EnqueueAsync(user.Email, subject, body);
        }

        // FR-AUTH-04: token hết hạn, đã dùng hoặc sai → INVALID_RESET_TOKEN; mật khẩu mới không đạt BR-AUTH-01 → WEAK_PASSWORD
        public async Task ResetPasswordAsync(ResetPasswordRequestDTO request)
        {
            var user = await _userManager.FindByEmailAsync(request.Email);
            if (user == null || user.IsAnonymized || !user.IsActive)
            {
                throw new AppException(ErrorCodes.InvalidResetToken);
            }

            var result = await _userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);
            if (!result.Succeeded)
            {
                var describer = new IdentityErrorDescriber();
                if (result.Errors.Any(e => e.Code == describer.InvalidToken().Code))
                {
                    throw new AppException(ErrorCodes.InvalidResetToken);
                }
                throw new AppException(ErrorCodes.WeakPassword, string.Join("; ", result.Errors.Select(e => e.Description)));
            }

            // Người dùng tự chọn mật khẩu mới nên không còn bị buộc đổi; mở khóa nếu đang bị khóa do nhập sai
            user.MustChangePassword = false;
            await _userManager.UpdateAsync(user);
            await _userManager.SetLockoutEndDateAsync(user, null);
            await _userManager.ResetAccessFailedCountAsync(user);

            await _sessionRevocationService.RevokeAllAsync(user);
            _userAuthStateService.Invalidate(user.Id);
            await _activityLogService.LogAsync(ActivityActions.PasswordReset, user.Id, EntityType, user.Id, "Tự đặt lại mật khẩu bằng email");
        }

        // Chỉ thêm refresh token mới vào context, nơi gọi lưu một lần cùng các thay đổi khác
        private async Task<AuthTokenDTO> IssueTokensAsync(
            AppUser user,
            Guid sessionId,
            bool isPersistent,
            DateTime sessionExpiresAt,
            string? ipAddress,
            DateTime now)
        {
            var role = (await _userManager.GetRolesAsync(user)).Single();
            var (accessToken, accessTokenExpiresAt) = _tokenService.CreateAccessToken(user, role, sessionId, now);

            var refreshToken = _tokenService.GenerateRefreshToken();
            var refreshTokenExpiresAt = Min(now.Add(RefreshTokenLifetime), sessionExpiresAt);
            _refreshTokenRepository.Add(new RefreshToken
            {
                UserId = user.Id,
                SessionId = sessionId,
                TokenHash = _tokenService.HashRefreshToken(refreshToken),
                IsPersistent = isPersistent,
                SessionExpiresAt = sessionExpiresAt,
                ExpiresAt = refreshTokenExpiresAt,
                CreatedAt = now,
                CreatedByIp = ipAddress
            });

            return new AuthTokenDTO
            {
                AccessToken = accessToken,
                AccessTokenExpiresAt = accessTokenExpiresAt,
                RefreshToken = refreshToken,
                RefreshTokenExpiresAt = refreshTokenExpiresAt,
                SessionExpiresAt = sessionExpiresAt,
                MustChangePassword = user.MustChangePassword
            };
        }

        private static void Revoke(IEnumerable<RefreshToken> tokens, RefreshTokenRevokedReason reason, DateTime now)
        {
            foreach (var token in tokens)
            {
                token.RevokedAt = now;
                token.RevokedReason = reason;
            }
        }

        private static DateTime Min(DateTime first, DateTime second)
        {
            return first < second ? first : second;
        }
    }
}
