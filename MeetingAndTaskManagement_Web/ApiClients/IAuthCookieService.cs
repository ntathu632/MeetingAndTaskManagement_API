using MeetingAndTaskManagement_Contracts.DTO.Auth;

namespace MeetingAndTaskManagement_Web.ApiClients
{
    public interface IAuthCookieService
    {
        Task SignInAsync(AuthTokenDTO tokens, CurrentUserDTO user, bool rememberMe);
        Task UpdateTokensAsync(AuthTokenDTO tokens);
        Task<string?> GetAccessTokenAsync();
        Task<string?> GetRefreshTokenAsync();
        Task SignOutAsync();
    }
}
