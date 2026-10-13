using System.IdentityModel.Tokens.Jwt;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Users;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    // FR-AUTH-08: hồ sơ cá nhân của người đang đăng nhập
    [ApiController]
    [Route("api/v1/profile")]
    [Authorize]
    public class ProfileController : ControllerBase
    {
        // Dư ra một chút so với giới hạn 2 MB của ảnh để chứa phần đầu của multipart
        private const long MaxRequestBytes = 3 * 1024 * 1024;

        private readonly IProfileService _profileService;

        public ProfileController(IProfileService profileService)
        {
            _profileService = profileService;
        }

        // Xem hồ sơ của chính mình.
        [HttpGet]
        public async Task<ActionResult<UserDTO>> Get()
        {
            return Ok(await _profileService.GetAsync(GetUserId()));
        }

        // Sửa họ tên, số điện thoại, chức danh của chính mình.
        [HttpPut]
        public async Task<ActionResult<UserDTO>> Update(UpdateProfileRequestDTO request)
        {
            return Ok(await _profileService.UpdateAsync(GetUserId(), request));
        }

        // Đổi ảnh đại diện. Nhận file qua multipart, kích thước thật do Service kiểm tra tiếp (tối đa 2 MB, PNG/JPG).
        [HttpPut("avatar")]
        [RequestSizeLimit(MaxRequestBytes)]
        public async Task<ActionResult<UserDTO>> UploadAvatar(IFormFile? file)
        {
            if (file == null)
            {
                throw new AppException(ErrorCodes.ValidationError, "Vui lòng chọn tệp ảnh");
            }

            await using var content = file.OpenReadStream();
            return Ok(await _profileService.UploadAvatarAsync(GetUserId(), file.FileName, file.ContentType, content));
        }

        // Id người đang đăng nhập nằm trong claim "sub" của JWT. Claim thiếu hoặc không phải số thì coi như chưa đăng nhập (401).
        private int GetUserId()
        {
            return int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
                ? userId
                : throw new AppException(ErrorCodes.Unauthorized);
        }
    }
}
