using System.IdentityModel.Tokens.Jwt;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Rooms;
using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Rooms;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    [ApiController]
    [Route("api/v1/rooms")]
    [Authorize]
    public class RoomsController : ControllerBase
    {
        private readonly IRoomService _roomService;

        public RoomsController(IRoomService roomService)
        {
            _roomService = roomService;
        }

        // FR-ROOM-03
        [HttpGet]
        public async Task<ActionResult<PagedResultDTO<RoomDTO>>> GetList([FromQuery] RoomQueryDTO query)
        {
            return Ok(await _roomService.GetListAsync(query, User.IsInRole(nameof(Role.Admin))));
        }

        // FR-ROOM-04: tìm phòng trống theo khung giờ, số người và thiết bị cần có
        [HttpGet("available")]
        public async Task<ActionResult<PagedResultDTO<RoomDTO>>> GetAvailable([FromQuery] RoomAvailabilityQueryDTO query)
        {
            return Ok(await _roomService.FindAvailableAsync(query));
        }

        // FR-ROOM-03: lịch sử dụng phòng trong khoảng ngày
        [HttpGet("{id:int}/schedule")]
        public async Task<ActionResult<List<RoomScheduleItemDTO>>> GetSchedule(int id, [FromQuery] RoomScheduleQueryDTO query)
        {
            var userId = int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var value)
                ? value
                : throw new AppException(ErrorCodes.Unauthorized);
            return Ok(await _roomService.GetScheduleAsync(id, query, userId, User.IsInRole(nameof(Role.Admin))));
        }

        // FR-ROOM-03
        [HttpGet("{id:int}")]
        public async Task<ActionResult<RoomDTO>> Get(int id)
        {
            return Ok(await _roomService.GetAsync(id, User.IsInRole(nameof(Role.Admin))));
        }

        // FR-ROOM-01
        [HttpPost]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<RoomDTO>> Create(SaveRoomRequestDTO request)
        {
            var room = await _roomService.CreateAsync(request);
            return CreatedAtAction(nameof(Get), new { id = room.Id }, room);
        }

        // FR-ROOM-01
        [HttpPut("{id:int}")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<RoomDTO>> Update(int id, SaveRoomRequestDTO request)
        {
            return Ok(await _roomService.UpdateAsync(id, request));
        }

        // FR-ROOM-02
        [HttpPost("{id:int}/deactivate")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<RoomDTO>> Deactivate(int id)
        {
            return Ok(await _roomService.SetActiveAsync(id, isActive: false));
        }

        // FR-ROOM-02
        [HttpPost("{id:int}/activate")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<RoomDTO>> Activate(int id)
        {
            return Ok(await _roomService.SetActiveAsync(id, isActive: true));
        }

        // FR-ROOM-02
        [HttpDelete("{id:int}")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<IActionResult> Delete(int id)
        {
            await _roomService.DeleteAsync(id);
            return NoContent();
        }
    }
}
