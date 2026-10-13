using MeetingAndTaskManagement_API.Services.Availability;
using MeetingAndTaskManagement_Contracts.DTO.Availability;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    // Endpoint 22 (FR-MTG-17): mọi người đã đăng nhập; chỉ trả khoảng bận, không trả tiêu đề
    [ApiController]
    [Route("api/v1/availability")]
    [Authorize]
    public class AvailabilityController : ControllerBase
    {
        private readonly IAvailabilityService _availabilityService;

        public AvailabilityController(IAvailabilityService availabilityService)
        {
            _availabilityService = availabilityService;
        }

        // Xem lịch rảnh/bận của nhiều người trong một khoảng thời gian, dùng cho màn hình chọn giờ họp.
        [HttpGet]
        public async Task<ActionResult<List<UserAvailabilityDTO>>> Get([FromQuery] AvailabilityQueryDTO query)
        {
            return Ok(await _availabilityService.GetAsync(query));
        }

        // BR-MTG-04a: ô chọn người báo trước ai đang bận ở khung giờ cuộc họp (chỉ trả khoảng giờ bận, không trả tiêu đề)
        [HttpGet("conflicts")]
        public async Task<ActionResult<List<UserConflictDTO>>> GetConflicts([FromQuery] ConflictQueryDTO query)
        {
            return Ok(await _availabilityService.GetConflictsAsync(query));
        }
    }
}
