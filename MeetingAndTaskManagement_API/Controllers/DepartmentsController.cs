using MeetingAndTaskManagement_API.Services.Users;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    // Phòng ban. Mọi người xem được, tạo/sửa/xóa chỉ Admin.
    [ApiController]
    [Route("api/v1/departments")]
    [Authorize]
    public class DepartmentsController : ControllerBase
    {
        private readonly IDepartmentService _departmentService;

        public DepartmentsController(IDepartmentService departmentService)
        {
            _departmentService = departmentService;
        }

        // Cây phòng ban (phòng cha chứa phòng con). (FR-USR-11)
        [HttpGet]
        public async Task<ActionResult<List<DepartmentTreeNodeDTO>>> GetTree()
        {
            return Ok(await _departmentService.GetTreeAsync());
        }

        // Chi tiết một phòng ban. (FR-USR-11)
        [HttpGet("{id:int}")]
        public async Task<ActionResult<DepartmentDTO>> Get(int id)
        {
            return Ok(await _departmentService.GetAsync(id));
        }

        // Thành viên của phòng ban. Admin thấy cả người đã vô hiệu, người khác chỉ thấy người đang hoạt động. (FR-USR-11)
        [HttpGet("{id:int}/members")]
        public async Task<ActionResult<List<DepartmentMemberDTO>>> GetMembers(int id)
        {
            return Ok(await _departmentService.GetMembersAsync(id, User.IsInRole(nameof(Role.Admin))));
        }

        // Tạo phòng ban mới (Admin). (FR-USR-09)
        [HttpPost]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<DepartmentDTO>> Create(SaveDepartmentRequestDTO request)
        {
            var department = await _departmentService.CreateAsync(request);
            return CreatedAtAction(nameof(Get), new { id = department.Id }, department);
        }

        // Sửa thông tin phòng ban, kể cả đổi phòng cha và chỉ định trưởng phòng (Admin). (FR-USR-09)
        [HttpPut("{id:int}")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<DepartmentDTO>> Update(int id, SaveDepartmentRequestDTO request)
        {
            return Ok(await _departmentService.UpdateAsync(id, request));
        }

        // Xóa phòng ban (Admin). Service từ chối nếu phòng còn người hoặc còn phòng con. (FR-USR-10)
        [HttpDelete("{id:int}")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<IActionResult> Delete(int id)
        {
            await _departmentService.DeleteAsync(id);
            return NoContent();
        }
    }
}
