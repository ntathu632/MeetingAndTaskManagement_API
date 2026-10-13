using System.IdentityModel.Tokens.Jwt;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Minutes;
using MeetingAndTaskManagement_Contracts.DTO.Minutes;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    // Endpoint 57, 58 (FR-MIN-01, FR-MIN-05)
    [ApiController]
    [Route("api/v1/meetings/{meetingId:int}/minutes")]
    [Authorize]
    public class MinutesController : ControllerBase
    {
        private readonly IMinutesService _minutesService;

        public MinutesController(IMinutesService minutesService)
        {
            _minutesService = minutesService;
        }

        // Xem biên bản của cuộc họp, kèm ETag trong header để lần lưu sau gửi lại.
        [HttpGet]
        public async Task<ActionResult<MinutesDTO>> Get(int meetingId)
        {
            var result = await _minutesService.GetAsync(meetingId, GetUserId(), IsAdmin());
            AddETag(result);
            return Ok(result.Minutes);
        }

        // Đã có biên bản: bắt buộc If-Match (không khớp → 412). Chưa có: bắt buộc If-None-Match: * (SRS 8.1, 9.1); thiếu cả hai → 428
        // Lưu biên bản (tạo mới hoặc sửa). Có sẵn rồi thì phải gửi If-Match; chưa có thì gửi If-None-Match: *; thiếu cả hai trả 428.
        [HttpPut]
        public async Task<ActionResult<MinutesDTO>> Save(int meetingId, SaveMinutesRequestDTO request)
        {
            var result = await _minutesService.SaveAsync(meetingId, GetUserId(), IsAdmin(), GetExpectedRowVersion(), request);
            AddETag(result);
            return Ok(result.Minutes);
        }

        // Gắn ETag (phiên bản mới của biên bản) vào header trả về.
        private void AddETag(MinutesResult result)
        {
            if (result.ETag != null)
            {
                Response.Headers.ETag = result.ETag;
            }
        }

        // null nghĩa là If-None-Match: *
        private byte[]? GetExpectedRowVersion()
        {
            if (Request.Headers.IfNoneMatch.ToString().Trim() == "*")
            {
                return null;
            }

            var header = Request.Headers.IfMatch.ToString();
            if (string.IsNullOrWhiteSpace(header))
            {
                throw new AppException(ErrorCodes.PreconditionRequired);
            }

            var value = header.Trim();
            if (value.StartsWith("W/", StringComparison.Ordinal))
            {
                value = value[2..];
            }
            value = value.Trim('"');

            var buffer = new byte[16];
            return Convert.TryFromBase64String(value, buffer, out var written) && written == 8
                ? buffer[..written]
                : throw new AppException(ErrorCodes.ValidationError, "Giá trị If-Match không hợp lệ");
        }

        // Người gọi có vai trò Admin hay không, để Service mở rộng phạm vi xem/sửa.
        private bool IsAdmin() => User.IsInRole(nameof(Role.Admin));

        // Id người đang đăng nhập nằm trong claim "sub" của JWT. Claim thiếu hoặc không phải số thì coi như chưa đăng nhập (401).
        private int GetUserId()
        {
            return int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
                ? userId
                : throw new AppException(ErrorCodes.Unauthorized);
        }
    }
}
