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

        [HttpGet]
        public async Task<ActionResult<MinutesDTO>> Get(int meetingId)
        {
            var result = await _minutesService.GetAsync(meetingId, GetUserId(), IsAdmin());
            AddETag(result);
            return Ok(result.Minutes);
        }

        // Đã có biên bản: bắt buộc If-Match (không khớp → 412). Chưa có: bắt buộc If-None-Match: * (SRS 8.1, 9.1); thiếu cả hai → 428
        [HttpPut]
        public async Task<ActionResult<MinutesDTO>> Save(int meetingId, SaveMinutesRequestDTO request)
        {
            var result = await _minutesService.SaveAsync(meetingId, GetUserId(), IsAdmin(), GetExpectedRowVersion(), request);
            AddETag(result);
            return Ok(result.Minutes);
        }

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

        private bool IsAdmin() => User.IsInRole(nameof(Role.Admin));

        private int GetUserId()
        {
            return int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
                ? userId
                : throw new AppException(ErrorCodes.Unauthorized);
        }
    }
}
