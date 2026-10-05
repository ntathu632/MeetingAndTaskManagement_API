using System.IdentityModel.Tokens.Jwt;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Users;
using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    [ApiController]
    [Route("api/v1/users")]
    [Authorize]
    public class UsersController : ControllerBase
    {
        private readonly IUserService _userService;
        private readonly IUserAccountService _userAccountService;
        private readonly IProfileService _profileService;

        public UsersController(IUserService userService, IUserAccountService userAccountService, IProfileService profileService)
        {
            _userService = userService;
            _userAccountService = userAccountService;
            _profileService = profileService;
        }

        // FR-USR-05
        [HttpGet]
        public async Task<ActionResult<PagedResultDTO<UserDTO>>> GetList([FromQuery] UserQueryDTO query)
        {
            return Ok(await _userService.GetListAsync(query, User.IsInRole(nameof(Role.Admin))));
        }

        // FR-USR-05
        [HttpGet("{id:int}")]
        public async Task<ActionResult<UserDTO>> Get(int id)
        {
            return Ok(await _userService.GetAsync(id, User.IsInRole(nameof(Role.Admin))));
        }

        // FR-AUTH-08: ảnh hiển thị trực tiếp trong trang (inline) nên khác với tệp đính kèm ở BR-FILE-01
        [HttpGet("{id:int}/avatar")]
        public async Task<IActionResult> GetAvatar(int id)
        {
            var avatar = await _profileService.GetAvatarAsync(id, User.IsInRole(nameof(Role.Admin)));
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers.CacheControl = "private, max-age=60";
            return File(avatar.Content, avatar.ContentType);
        }

        // FR-USR-01
        [HttpPost]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<UserCreatedDTO>> Create(CreateUserRequestDTO request)
        {
            var created = await _userAccountService.CreateAsync(request);
            return CreatedAtAction(nameof(Get), new { id = created.User.Id }, created);
        }

        // FR-USR-02
        [HttpPut("{id:int}")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<UserDTO>> Update(int id, SaveUserRequestDTO request)
        {
            return Ok(await _userAccountService.UpdateAsync(id, request));
        }

        // FR-USR-03
        [HttpPost("{id:int}/deactivate")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<IActionResult> Deactivate(int id)
        {
            await _userAccountService.DeactivateAsync(id, GetCurrentUserId());
            return NoContent();
        }

        // FR-USR-12
        [HttpPost("{id:int}/anonymize")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<IActionResult> Anonymize(int id)
        {
            await _userAccountService.AnonymizeAsync(id, GetCurrentUserId());
            return NoContent();
        }

        // FR-USR-03
        [HttpPost("{id:int}/activate")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<IActionResult> Activate(int id)
        {
            await _userAccountService.ActivateAsync(id);
            return NoContent();
        }

        // FR-USR-04
        [HttpPut("{id:int}/role")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<UserDTO>> ChangeRole(int id, ChangeRoleRequestDTO request)
        {
            return Ok(await _userAccountService.ChangeRoleAsync(id, request));
        }

        // FR-USR-06
        [HttpPost("{id:int}/reset-password")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<TemporaryPasswordDTO>> ResetPassword(int id)
        {
            return Ok(await _userAccountService.ResetPasswordAsync(id));
        }

        private int GetCurrentUserId()
        {
            return int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
                ? userId
                : throw new AppException(ErrorCodes.Unauthorized);
        }
    }
}
