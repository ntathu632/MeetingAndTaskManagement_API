using Microsoft.AspNetCore.RateLimiting;
using MeetingAndTaskManagement_API.Middlewares;
using System.IdentityModel.Tokens.Jwt;
using MeetingAndTaskManagement_API.CustomActionFilter;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Auth;
using MeetingAndTaskManagement_Contracts.DTO.Auth;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    // Đăng nhập, làm mới phiên, đăng xuất, quên và đổi mật khẩu.
    [ApiController]
    [Route("api/v1/auth")]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;

        public AuthController(IAuthService authService)
        {
            _authService = authService;
        }

        // Đăng nhập, trả access token và refresh token. Có giới hạn số lần thử theo IP để chống dò mật khẩu. (FR-AUTH-01, FR-AUTH-07)
        [HttpPost("login")]
        [EnableRateLimiting(RateLimitPolicies.Login)]
        [AllowAnonymous]
        public async Task<ActionResult<AuthTokenDTO>> Login(LoginRequestDTO request)
        {
            return Ok(await _authService.LoginAsync(request, GetIpAddress()));
        }


        // Gửi email đặt lại mật khẩu. Luôn trả 200 kể cả khi email không có trong hệ thống, để người ngoài không dò được email nào tồn tại (FR-AUTH-04)
        [HttpPost("forgot-password")]
        [EnableRateLimiting(RateLimitPolicies.ForgotPassword)]
        [AllowAnonymous]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordRequestDTO request)
        {
            await _authService.ForgotPasswordAsync(request);
            return Ok();
        }

        // Đặt mật khẩu mới bằng mã trong email. (FR-AUTH-04)
        [HttpPost("reset-password")]
        [AllowAnonymous]
        public async Task<IActionResult> ResetPassword(ResetPasswordRequestDTO request)
        {
            await _authService.ResetPasswordAsync(request);
            return Ok();
        }

        // Đổi refresh token lấy cặp token mới khi access token hết hạn. Gọi được cả khi tài khoản đang bị buộc đổi mật khẩu. (FR-AUTH-02)
        [HttpPost("refresh")]
        [AllowAnonymous]
        [AllowWhenPasswordChangeRequired]
        public async Task<ActionResult<AuthTokenDTO>> Refresh(RefreshTokenRequestDTO request)
        {
            return Ok(await _authService.RefreshAsync(request, GetIpAddress()));
        }

        // Đăng xuất: thu hồi phiên (session) hiện tại. (FR-AUTH-03)
        [HttpPost("logout")]
        [Authorize]
        [AllowWhenPasswordChangeRequired]
        public async Task<IActionResult> Logout()
        {
            await _authService.LogoutAsync(GetSessionId());
            return NoContent();
        }

        // Thông tin người đang đăng nhập (vai trò, có phải đổi mật khẩu không). (FR-AUTH-10)
        [HttpGet("me")]
        [Authorize]
        [AllowWhenPasswordChangeRequired]
        public async Task<ActionResult<CurrentUserDTO>> Me()
        {
            return Ok(await _authService.GetCurrentUserAsync(GetUserId(), GetSessionId()));
        }

        // Đổi mật khẩu khi đã đăng nhập. Mật khẩu cũ phải đúng; Service sẽ thu hồi các phiên khác. (FR-AUTH-05, FR-AUTH-06)
        [HttpPost("change-password")]
        [Authorize]
        [AllowWhenPasswordChangeRequired]
        public async Task<IActionResult> ChangePassword(ChangePasswordRequestDTO request)
        {
            await _authService.ChangePasswordAsync(GetUserId(), GetSessionId(), request);
            return NoContent();
        }

        // Id người đang đăng nhập nằm trong claim "sub" của JWT. Claim thiếu hoặc không phải số thì coi như chưa đăng nhập (401).
        private int GetUserId()
        {
            return int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
                ? userId
                : throw new AppException(ErrorCodes.Unauthorized);
        }

        // Mã phiên đăng nhập nằm trong claim "sid" của JWT, dùng để biết phải thu hồi phiên nào khi đăng xuất.
        private Guid GetSessionId()
        {
            return Guid.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sid)?.Value, out var sessionId)
                ? sessionId
                : throw new AppException(ErrorCodes.Unauthorized);
        }

        // IP của người gọi, ghi vào refresh token để truy vết.
        private string? GetIpAddress()
        {
            return HttpContext.Connection.RemoteIpAddress?.ToString();
        }
    }
}
