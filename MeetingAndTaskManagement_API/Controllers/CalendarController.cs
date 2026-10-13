using System.IdentityModel.Tokens.Jwt;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Calendar;
using MeetingAndTaskManagement_Contracts.DTO.Calendar;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    // Endpoint 98 (FR-CAL-01, 02): chỉ trả dữ liệu của chính người đăng nhập
    [ApiController]
    [Route("api/v1/calendar")]
    [Authorize]
    public class CalendarController : ControllerBase
    {
        private readonly ICalendarService _calendarService;

        public CalendarController(ICalendarService calendarService)
        {
            _calendarService = calendarService;
        }

        // Trả các sự kiện trong khoảng from..to của người đang đăng nhập (cuộc họp đã nhận lời và hạn công việc).
        [HttpGet]
        public async Task<ActionResult<List<CalendarEventDTO>>> GetEvents([FromQuery] CalendarQueryDTO query)
        {
            // Lấy id người dùng từ claim "sub" trong JWT, không có thì trả 401.
            var userId = int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var value)
                ? value
                : throw new AppException(ErrorCodes.Unauthorized);
            return Ok(await _calendarService.GetEventsAsync(userId, query));
        }
    }
}
