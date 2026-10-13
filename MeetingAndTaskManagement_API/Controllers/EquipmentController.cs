using MeetingAndTaskManagement_API.Services.Rooms;
using MeetingAndTaskManagement_Contracts.DTO.Rooms;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    // Danh mục thiết bị của phòng họp (máy chiếu, loa...).
    [ApiController]
    [Route("api/v1/equipment")]
    [Authorize]
    public class EquipmentController : ControllerBase
    {
        private readonly IEquipmentService _equipmentService;

        public EquipmentController(IEquipmentService equipmentService)
        {
            _equipmentService = equipmentService;
        }

        // Lấy danh sách thiết bị (FR-ROOM-05).
        // includeInactive chỉ có tác dụng với Admin, người khác luôn nhận thiết bị đang dùng.
        [HttpGet]
        public async Task<ActionResult<List<EquipmentDTO>>> GetAll([FromQuery] bool includeInactive = false)
        {
            var canSeeInactive = includeInactive && User.IsInRole(nameof(Role.Admin));
            return Ok(await _equipmentService.GetAllAsync(canSeeInactive));
        }

        // Chỉ để CreatedAtAction trỏ tới sau khi thêm; SRS không có endpoint xem một thiết bị
        // Xem một thiết bị.
        [HttpGet("{id:int}")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<EquipmentDTO>> Get(int id)
        {
            return Ok(await _equipmentService.GetAsync(id));
        }

        // Thêm thiết bị mới (Admin). (FR-ROOM-05)
        [HttpPost]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<EquipmentDTO>> Create(SaveEquipmentRequestDTO request)
        {
            var equipment = await _equipmentService.CreateAsync(request);
            return CreatedAtAction(nameof(Get), new { id = equipment.Id }, equipment);
        }

        // Đổi tên thiết bị (Admin). (FR-ROOM-05)
        [HttpPut("{id:int}")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<EquipmentDTO>> Update(int id, SaveEquipmentRequestDTO request)
        {
            return Ok(await _equipmentService.UpdateAsync(id, request));
        }

        // Ngừng dùng thiết bị. Không xóa hẳn để các phòng đang gắn thiết bị này không bị mất dữ liệu. (FR-ROOM-05)
        [HttpPost("{id:int}/deactivate")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<EquipmentDTO>> Deactivate(int id)
        {
            return Ok(await _equipmentService.SetActiveAsync(id, isActive: false));
        }

        // Cho dùng lại thiết bị đã ngừng. (FR-ROOM-05)
        [HttpPost("{id:int}/activate")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<EquipmentDTO>> Activate(int id)
        {
            return Ok(await _equipmentService.SetActiveAsync(id, isActive: true));
        }
    }
}
