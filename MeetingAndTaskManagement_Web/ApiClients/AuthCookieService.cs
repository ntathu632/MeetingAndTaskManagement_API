using System.Security.Claims;
using MeetingAndTaskManagement_Contracts.DTO.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace MeetingAndTaskManagement_Web.ApiClients
{
    // SRS 2.2: access token và refresh token nằm trong cookie xác thực đã mã hóa của MVC
    public class AuthCookieService : IAuthCookieService
    {
        private const string AccessTokenName = "access_token";
        private const string RefreshTokenName = "refresh_token";
        // Token vừa refresh trong request hiện tại, cookie mới chỉ có hiệu lực từ request sau
        private const string RefreshedTokensItemKey = "RefreshedTokens";

        private readonly IHttpContextAccessor _httpContextAccessor;

        public AuthCookieService(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        private HttpContext HttpContext => _httpContextAccessor.HttpContext
            ?? throw new InvalidOperationException("Không có HttpContext");

        public async Task SignInAsync(AuthTokenDTO tokens, CurrentUserDTO user, bool rememberMe)
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new(ClaimTypes.Name, user.FullName),
                new(ClaimTypes.Email, user.Email),
                new(ClaimTypes.Role, user.Role)
            };
            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

            // "Ghi nhớ đăng nhập": cookie lâu dài, ngược lại là cookie phiên mất khi đóng trình duyệt
            var properties = new AuthenticationProperties { IsPersistent = rememberMe };
            SetTokens(properties, tokens);

            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity), properties);
            HttpContext.Items[RefreshedTokensItemKey] = tokens;
        }

        public async Task UpdateTokensAsync(AuthTokenDTO tokens)
        {
            var result = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            if (!result.Succeeded || result.Principal == null)
            {
                return;
            }

            SetTokens(result.Properties, tokens);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, result.Principal, result.Properties);
            HttpContext.Items[RefreshedTokensItemKey] = tokens;
        }

        public async Task<string?> GetAccessTokenAsync()
        {
            if (HttpContext.Items[RefreshedTokensItemKey] is AuthTokenDTO refreshed)
            {
                return refreshed.AccessToken;
            }
            return await HttpContext.GetTokenAsync(CookieAuthenticationDefaults.AuthenticationScheme, AccessTokenName);
        }

        public async Task<string?> GetRefreshTokenAsync()
        {
            if (HttpContext.Items[RefreshedTokensItemKey] is AuthTokenDTO refreshed)
            {
                return refreshed.RefreshToken;
            }
            return await HttpContext.GetTokenAsync(CookieAuthenticationDefaults.AuthenticationScheme, RefreshTokenName);
        }

        public async Task SignOutAsync()
        {
            HttpContext.Items.Remove(RefreshedTokensItemKey);
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }

        private static void SetTokens(AuthenticationProperties properties, AuthTokenDTO tokens)
        {
            properties.StoreTokens(new[]
            {
                new AuthenticationToken { Name = AccessTokenName, Value = tokens.AccessToken },
                new AuthenticationToken { Name = RefreshTokenName, Value = tokens.RefreshToken }
            });
            // Cookie hết hạn cùng refresh token và không vượt mốc tuyệt đối của phiên (BR-AUTH-08)
            properties.ExpiresUtc = tokens.RefreshTokenExpiresAt;
            properties.AllowRefresh = false;
        }
    }
}
