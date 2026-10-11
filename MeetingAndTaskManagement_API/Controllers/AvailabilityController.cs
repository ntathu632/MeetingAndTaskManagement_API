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

        [HttpGet]
        public async Task<ActionResult<List<UserAvailabilityDTO>>> Get([FromQuery] AvailabilityQueryDTO query)
        {
            return Ok(await _availabilityService.GetAsync(query));
        }
    }
}
