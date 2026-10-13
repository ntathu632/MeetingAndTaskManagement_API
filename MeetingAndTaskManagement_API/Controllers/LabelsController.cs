using MeetingAndTaskManagement_API.Services.Labels;
using MeetingAndTaskManagement_Contracts.DTO.Labels;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    // Danh mục nhãn gắn cho công việc. Ai đăng nhập cũng xem được, thêm/sửa/xóa chỉ Admin.
    [ApiController]
    [Route("api/v1/labels")]
    [Authorize]
    public class LabelsController : ControllerBase
    {
        private readonly ILabelService _labelService;

        public LabelsController(ILabelService labelService)
        {
            _labelService = labelService;
        }

        // Lấy tất cả nhãn. (FR-TSK-15)
        [HttpGet]
        public async Task<ActionResult<List<LabelDTO>>> GetAll()
        {
            return Ok(await _labelService.GetAllAsync());
        }

        // Thêm nhãn mới (Admin). (FR-TSK-15)
        [HttpPost]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<LabelDTO>> Create(SaveLabelRequestDTO request)
        {
            var label = await _labelService.CreateAsync(request);
            return CreatedAtAction(nameof(GetAll), label);
        }

        // Sửa tên/màu nhãn (Admin). (FR-TSK-15)
        [HttpPut("{id:int}")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<ActionResult<LabelDTO>> Update(int id, SaveLabelRequestDTO request)
        {
            return Ok(await _labelService.UpdateAsync(id, request));
        }

        // Xóa nhãn (Admin). (FR-TSK-15)
        [HttpDelete("{id:int}")]
        [Authorize(Roles = nameof(Role.Admin))]
        public async Task<IActionResult> Delete(int id)
        {
            await _labelService.DeleteAsync(id);
            return NoContent();
        }
    }
}
