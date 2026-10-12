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
    [ApiController]
    [Route("api/v1/auth")]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;

        public AuthController(IAuthService authService)
        {
            _authService = authService;
        }

        // FR-AUTH-01, FR-AUTH-07
        [HttpPost("login")]
        [EnableRateLimiting(RateLimitPolicies.Login)]
        [AllowAnonymous]
        public async Task<ActionResult<AuthTokenDTO>> Login(LoginRequestDTO request)
        {
            return Ok(await _authService.LoginAsync(request, GetIpAddress()));
        }


        // FR-AUTH-04: luôn trả 200 dù email có tồn tại hay không
        [HttpPost("forgot-password")]
        [EnableRateLimiting(RateLimitPolicies.ForgotPassword)]
        [AllowAnonymous]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordRequestDTO request)
        {
            await _authService.ForgotPasswordAsync(request);
            return Ok();
        }

        // FR-AUTH-04
        [HttpPost("reset-password")]
        [AllowAnonymous]
        public async Task<IActionResult> ResetPassword(ResetPasswordRequestDTO request)
        {
            await _authService.ResetPasswordAsync(request);
            return Ok();
        }

        // FR-AUTH-02
        [HttpPost("refresh")]
        [AllowAnonymous]
        [AllowWhenPasswordChangeRequired]
        public async Task<ActionResult<AuthTokenDTO>> Refresh(RefreshTokenRequestDTO request)
        {
            return Ok(await _authService.RefreshAsync(request, GetIpAddress()));
        }

        // FR-AUTH-03
        [HttpPost("logout")]
        [Authorize]
        [AllowWhenPasswordChangeRequired]
        public async Task<IActionResult> Logout()
        {
            await _authService.LogoutAsync(GetSessionId());
            return NoContent();
        }

        // FR-AUTH-10
        [HttpGet("me")]
        [Authorize]
        [AllowWhenPasswordChangeRequired]
        public async Task<ActionResult<CurrentUserDTO>> Me()
        {
            return Ok(await _authService.GetCurrentUserAsync(GetUserId(), GetSessionId()));
        }

        // FR-AUTH-05, FR-AUTH-06
        [HttpPost("change-password")]
        [Authorize]
        [AllowWhenPasswordChangeRequired]
        public async Task<IActionResult> ChangePassword(ChangePasswordRequestDTO request)
        {
            await _authService.ChangePasswordAsync(GetUserId(), GetSessionId(), request);
            return NoContent();
        }

        private int GetUserId()
        {
            return int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
                ? userId
                : throw new AppException(ErrorCodes.Unauthorized);
        }

        private Guid GetSessionId()
        {
            return Guid.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sid)?.Value, out var sessionId)
                ? sessionId
                : throw new AppException(ErrorCodes.Unauthorized);
        }

        private string? GetIpAddress()
        {
            return HttpContext.Connection.RemoteIpAddress?.ToString();
        }
    }
}
