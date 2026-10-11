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

        // FR-AUTH-04: luôn hoàn tất mà không cho biết email có tồn tại hay không; có tồn tại thì xếp email chứa liên kết đặt lại mật khẩu
        Task ForgotPasswordAsync(ForgotPasswordRequestDTO request);

        // FR-AUTH-04: đặt mật khẩu mới bằng token trong email; thành công thì thu hồi mọi phiên (BR-AUTH-04)
        Task ResetPasswordAsync(ResetPasswordRequestDTO request);
    }
}
