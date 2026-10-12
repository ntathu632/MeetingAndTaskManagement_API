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
        private readonly IUserTransferService _userTransferService;
        private readonly IUserImportService _userImportService;
        private readonly IUserExportService _userExportService;

        public UsersController(IUserService userService, IUserAccountService userAccountService, IProfileService profileService, IUserTransferService userTransferService, IUserImportService userImportService, IUserExportService userExportService)
        {
            _userExportService = userExportService;
            _userTransferService = userTransferService;
            _userImportService = userImportService;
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

        // FR-USR-08: tệp .xlsx, cột Họ tên, Email, SĐT, Chức danh, Mã phòng ban, Vai trò; dòng lỗi được trả về kèm lý do
        [HttpPost("import")]
        [Authorize(Roles = nameof(Role.Admin))]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(UserImportLimits.MaxFileBytes + 1024 * 1024)]
        public async Task<ActionResult<UserImportResultDTO>> Import(IFormFile? file)
        {
            if (file == null || file.Length == 0)
            {
                throw new AppException(ErrorCodes.ValidationError, "Vui lòng chọn tệp Excel cần import");
            }

            await using var stream = file.OpenReadStream();
            return Ok(await _userImportService.ImportAsync(stream, file.FileName, file.Length));
        }

        // Xuất Excel người dùng khớp bộ lọc, mỗi phòng ban một sheet
        [HttpGet("export")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<IActionResult> Export([FromQuery] UserQueryDTO query)
        {
            var content = await _userExportService.ExportAsync(query);
            return File(content, UserExcelWriter.ContentType, $"nguoi-dung-{DateTime.UtcNow.AddHours(7):yyyyMMdd}.xlsx");
        }

        // FR-USR-08: xem trước tệp import, kiểm tra từng dòng nhưng chưa tạo tài khoản nào
        [HttpPost("import/preview")]
        [Authorize(Roles = nameof(Role.Admin))]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(UserImportLimits.MaxFileBytes + 1024 * 1024)]
        public async Task<ActionResult<UserImportPreviewDTO>> PreviewImport(IFormFile? file)
        {
            if (file == null || file.Length == 0)
            {
                throw new AppException(ErrorCodes.ValidationError, "Vui lòng chọn tệp Excel cần import");
            }

            await using var stream = file.OpenReadStream();
            return Ok(await _userImportService.PreviewAsync(stream, file.FileName, file.Length));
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

        // FR-USR-03, FR-USR-07
        [HttpGet("{id:int}/open-items")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<UserOpenItemsDTO>> GetOpenItems(int id)
        {
            return Ok(await _userTransferService.GetOpenItemsAsync(id));
        }

        // FR-USR-07
        [HttpPost("{id:int}/transfer")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<TransferUserResultDTO>> Transfer(int id, [FromBody] TransferUserRequestDTO request)
        {
            return Ok(await _userTransferService.TransferAsync(id, GetCurrentUserId(), request));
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
