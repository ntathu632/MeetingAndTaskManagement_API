using MeetingAndTaskManagement_Contracts.DTO.Auth;

namespace MeetingAndTaskManagement_API.Services.Auth
{
    public interface IAuthService
    {
        Task<AuthTokenDTO> LoginAsync(LoginRequestDTO request, string? ipAddress);
        Task<AuthTokenDTO> RefreshAsync(RefreshTokenRequestDTO request, string? ipAddress);
        Task LogoutAsync(Guid sessionId);
        Task<CurrentUserDTO> GetCurrentUserAsync(int userId, Guid sessionId);
        Task ChangePasswordAsync(int userId, Guid sessionId, ChangePasswordRequestDTO request);
    }
}
