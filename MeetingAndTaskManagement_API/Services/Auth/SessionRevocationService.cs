using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Auth;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.AspNetCore.Identity;

namespace MeetingAndTaskManagement_API.Services.Auth
{
    // Dùng cho các sự kiện thu hồi phiên của BR-AUTH-04: đổi email, vô hiệu, đổi vai trò, đặt lại mật khẩu...
    public class SessionRevocationService : ISessionRevocationService
    {
        private readonly UserManager<AppUser> _userManager;
        private readonly IRefreshTokenRepository _refreshTokenRepository;
        private readonly IUserAuthStateService _userAuthStateService;

        public SessionRevocationService(
            UserManager<AppUser> userManager,
            IRefreshTokenRepository refreshTokenRepository,
            IUserAuthStateService userAuthStateService)
        {
            _userManager = userManager;
            _refreshTokenRepository = refreshTokenRepository;
            _userAuthStateService = userAuthStateService;
        }

        public async Task RevokeAllAsync(AppUser user)
        {
            var result = await _userManager.UpdateSecurityStampAsync(user);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException($"Không đổi được security stamp: {string.Join("; ", result.Errors.Select(e => e.Description))}");
            }

            var now = DateTime.UtcNow;
            foreach (var token in await _refreshTokenRepository.GetActiveByUserIdAsync(user.Id))
            {
                token.RevokedAt = now;
                token.RevokedReason = RefreshTokenRevokedReason.SessionRevoked;
            }
            await _refreshTokenRepository.SaveChangesAsync();

            _userAuthStateService.Invalidate(user.Id);
        }
    }
}
