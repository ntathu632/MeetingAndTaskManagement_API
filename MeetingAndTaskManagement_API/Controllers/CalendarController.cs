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

        [HttpGet]
        public async Task<ActionResult<List<CalendarEventDTO>>> GetEvents([FromQuery] CalendarQueryDTO query)
        {
            var userId = int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var value)
                ? value
                : throw new AppException(ErrorCodes.Unauthorized);
            return Ok(await _calendarService.GetEventsAsync(userId, query));
        }
    }
}
