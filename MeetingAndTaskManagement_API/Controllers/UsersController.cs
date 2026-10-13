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
    // Người dùng: ai đăng nhập cũng xem được danh bạ, còn tạo/sửa/vô hiệu/import... chỉ Admin.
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

        // Danh sách người dùng. Admin thấy cả người bị vô hiệu và đủ thông tin, người khác chỉ thấy người đang hoạt động với vài trường cơ bản. (FR-USR-05)
        [HttpGet]
        public async Task<ActionResult<PagedResultDTO<UserDTO>>> GetList([FromQuery] UserQueryDTO query)
        {
            return Ok(await _userService.GetListAsync(query, User.IsInRole(nameof(Role.Admin))));
        }

        // Chi tiết một người dùng (mức thông tin phụ thuộc người gọi có phải Admin hay không). (FR-USR-05)
        [HttpGet("{id:int}")]
        public async Task<ActionResult<UserDTO>> Get(int id)
        {
            return Ok(await _userService.GetAsync(id, User.IsInRole(nameof(Role.Admin))));
        }

        // Trả ảnh đại diện để hiển thị thẳng trong trang. Cho trình duyệt nhớ 60 giây (max-age) cho đỡ tải lại mỗi lần (FR-AUTH-08)
        [HttpGet("{id:int}/avatar")]
        public async Task<IActionResult> GetAvatar(int id)
        {
            var avatar = await _profileService.GetAvatarAsync(id, User.IsInRole(nameof(Role.Admin)));
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers.CacheControl = "private, max-age=60";
            return File(avatar.Content, avatar.ContentType);
        }

        // Tạo tài khoản mới, trả kèm mật khẩu tạm để Admin đưa cho người dùng. (FR-USR-01)
        [HttpPost]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<UserCreatedDTO>> Create(CreateUserRequestDTO request)
        {
            var created = await _userAccountService.CreateAsync(request);
            return CreatedAtAction(nameof(Get), new { id = created.User.Id }, created);
        }

        // Import người dùng từ file Excel. Hợp lệ dòng nào tạo dòng đó, dòng lỗi trả về kèm lý do (FR-USR-08)
        // Dòng lỗi được trả về kèm lý do.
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
        // Xuất danh sách người dùng khớp bộ lọc ra Excel, mỗi phòng ban một sheet.
        [HttpGet("export")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<IActionResult> Export([FromQuery] UserQueryDTO query)
        {
            var content = await _userExportService.ExportAsync(query);
            return File(content, UserExcelWriter.ContentType, $"nguoi-dung-{DateTime.UtcNow.AddHours(7):yyyyMMdd}.xlsx");
        }

        // Import bước 1: đọc và kiểm tra file nhưng chưa tạo gì, để Admin xem trước (FR-USR-08)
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

        // Sửa thông tin người dùng (Admin). (FR-USR-02)
        [HttpPut("{id:int}")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<UserDTO>> Update(int id, SaveUserRequestDTO request)
        {
            return Ok(await _userAccountService.UpdateAsync(id, request));
        }

        // Vô hiệu tài khoản. Truyền thêm id Admin đang thao tác để không tự vô hiệu chính mình. (FR-USR-03)
        [HttpPost("{id:int}/deactivate")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<IActionResult> Deactivate(int id)
        {
            await _userAccountService.DeactivateAsync(id, GetCurrentUserId());
            return NoContent();
        }

        // Liệt kê cuộc họp và công việc còn mở của người này, để biết cần chuyển giao những gì trước khi nghỉ. (FR-USR-03, FR-USR-07)
        [HttpGet("{id:int}/open-items")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<UserOpenItemsDTO>> GetOpenItems(int id)
        {
            return Ok(await _userTransferService.GetOpenItemsAsync(id));
        }

        // Chuyển giao công việc và cuộc họp của người sắp nghỉ sang người khác. (FR-USR-07)
        [HttpPost("{id:int}/transfer")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<TransferUserResultDTO>> Transfer(int id, [FromBody] TransferUserRequestDTO request)
        {
            return Ok(await _userTransferService.TransferAsync(id, GetCurrentUserId(), request));
        }

        // Ẩn danh hóa tài khoản đã nghỉ: xóa thông tin cá nhân nhưng giữ lại lịch sử công việc và cuộc họp. (FR-USR-12)
        [HttpPost("{id:int}/anonymize")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<IActionResult> Anonymize(int id)
        {
            await _userAccountService.AnonymizeAsync(id, GetCurrentUserId());
            return NoContent();
        }

        // Kích hoạt lại tài khoản đã vô hiệu. (FR-USR-03)
        [HttpPost("{id:int}/activate")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<IActionResult> Activate(int id)
        {
            await _userAccountService.ActivateAsync(id);
            return NoContent();
        }

        // Đổi vai trò hệ thống (Member, Manager, Admin). (FR-USR-04)
        [HttpPut("{id:int}/role")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<UserDTO>> ChangeRole(int id, ChangeRoleRequestDTO request)
        {
            return Ok(await _userAccountService.ChangeRoleAsync(id, request));
        }

        // Đặt lại mật khẩu: sinh mật khẩu tạm và buộc người dùng đổi ở lần đăng nhập sau. (FR-USR-06)
        [HttpPost("{id:int}/reset-password")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<TemporaryPasswordDTO>> ResetPassword(int id)
        {
            return Ok(await _userAccountService.ResetPasswordAsync(id));
        }

        // Id Admin đang thao tác, lấy từ claim "sub" của JWT.
        private int GetCurrentUserId()
        {
            return int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
                ? userId
                : throw new AppException(ErrorCodes.Unauthorized);
        }
    }
}
