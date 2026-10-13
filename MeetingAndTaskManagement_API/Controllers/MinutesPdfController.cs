using System.IdentityModel.Tokens.Jwt;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Minutes;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    // Endpoint 59 (FR-MIN-06): xuất biên bản ra PDF, người xem được cuộc họp thì xuất được
    [ApiController]
    [Route("api/v1/meetings/{meetingId:int}/minutes/pdf")]
    [Authorize]
    public class MinutesPdfController : ControllerBase
    {
        private readonly IMinutesPdfService _pdfService;

        public MinutesPdfController(IMinutesPdfService pdfService)
        {
            _pdfService = pdfService;
        }

        // Xuất biên bản ra file PDF cho trình duyệt tải về.
        [HttpGet]
        public async Task<IActionResult> Get(int meetingId)
        {
            // Lấy id người dùng từ claim "sub" trong JWT, không có thì trả 401.
            var userId = int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var value)
                ? value
                : throw new AppException(ErrorCodes.Unauthorized);
            var (content, fileName) = await _pdfService.GenerateAsync(meetingId, userId, User.IsInRole(nameof(Role.Admin)));
            return File(content, "application/pdf", fileName);
        }
    }
}
