using MeetingAndTaskManagement_API.Services.Users;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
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

        // FR-USR-11
        [HttpGet]
        public async Task<ActionResult<List<DepartmentTreeNodeDTO>>> GetTree()
        {
            return Ok(await _departmentService.GetTreeAsync());
        }

        // FR-USR-11
        [HttpGet("{id:int}")]
        public async Task<ActionResult<DepartmentDTO>> Get(int id)
        {
            return Ok(await _departmentService.GetAsync(id));
        }

        // FR-USR-11
        [HttpGet("{id:int}/members")]
        public async Task<ActionResult<List<DepartmentMemberDTO>>> GetMembers(int id)
        {
            return Ok(await _departmentService.GetMembersAsync(id, User.IsInRole(nameof(Role.Admin))));
        }

        // FR-USR-09
        [HttpPost]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<DepartmentDTO>> Create(SaveDepartmentRequestDTO request)
        {
            var department = await _departmentService.CreateAsync(request);
            return CreatedAtAction(nameof(Get), new { id = department.Id }, department);
        }

        // FR-USR-09
        [HttpPut("{id:int}")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<DepartmentDTO>> Update(int id, SaveDepartmentRequestDTO request)
        {
            return Ok(await _departmentService.UpdateAsync(id, request));
        }

        // FR-USR-10
        [HttpDelete("{id:int}")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<IActionResult> Delete(int id)
        {
            await _departmentService.DeleteAsync(id);
            return NoContent();
        }
    }
}
