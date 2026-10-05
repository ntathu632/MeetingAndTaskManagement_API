using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;

namespace MeetingAndTaskManagement_API.Services.Auth
{
    public class UserAuthStateService : IUserAuthStateService
    {
        // BR-AUTH-04: security stamp được cache tối đa 60 giây
        private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(60);

        private readonly UserManager<AppUser> _userManager;
        private readonly IMemoryCache _cache;

        public UserAuthStateService(UserManager<AppUser> userManager, IMemoryCache cache)
        {
            _userManager = userManager;
            _cache = cache;
        }

        public async Task<UserAuthState?> GetAsync(int userId)
        {
            if (_cache.TryGetValue(CacheKey(userId), out UserAuthState? cached))
            {
                return cached;
            }

            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user == null)
            {
                return null;
            }

            var state = new UserAuthState
            {
                SecurityStamp = user.SecurityStamp ?? string.Empty,
                MustChangePassword = user.MustChangePassword
            };
            _cache.Set(CacheKey(userId), state, CacheDuration);
            return state;
        }

        public void Invalidate(int userId)
        {
            _cache.Remove(CacheKey(userId));
        }

        private static string CacheKey(int userId) => $"auth-state:{userId}";
    }
}
