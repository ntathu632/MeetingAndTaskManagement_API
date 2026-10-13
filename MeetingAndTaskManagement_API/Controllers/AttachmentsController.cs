using System.IdentityModel.Tokens.Jwt;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Attachments;
using MeetingAndTaskManagement_API.Services.Files;
using MeetingAndTaskManagement_Contracts.DTO.Attachments;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    // Endpoint 94 – 97 (FR-MIN-07, FR-TSK-13). Quyền theo từng đối tượng do AttachmentService kiểm tra
    [ApiController]
    [Route("api/v1/attachments")]
    [Authorize]
    public class AttachmentsController : ControllerBase
    {
        // Dư ra một chút so với giới hạn 10 MB của tệp để chứa phần đầu của multipart
        private const long MaxRequestBytes = AttachmentFileRules.MaxBytes + 1024 * 1024;

        private readonly IAttachmentService _attachmentService;

        public AttachmentsController(IAttachmentService attachmentService)
        {
            _attachmentService = attachmentService;
        }

        // Danh sách tệp đính kèm của một cuộc họp hoặc công việc (entityType + entityId).
        [HttpGet]
        public async Task<ActionResult<AttachmentListDTO>> GetList([FromQuery] AttachmentEntityType entityType, [FromQuery] int entityId)
        {
            EnsureEntityType(entityType);
            return Ok(await _attachmentService.ListAsync(entityType, entityId, GetUserId(), IsAdmin()));
        }

        // Tải tệp lên. Controller chỉ kiểm tra có file và loại đối tượng hợp lệ; đuôi tệp, kích thước, số lượng và quyền do Service kiểm tra.
        [HttpPost]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(MaxRequestBytes)]
        public async Task<ActionResult<AttachmentDTO>> Upload([FromForm] AttachmentEntityType entityType, [FromForm] int entityId, IFormFile? file)
        {
            EnsureEntityType(entityType);
            if (file == null || file.Length == 0)
            {
                throw new AppException(ErrorCodes.ValidationError, "Vui lòng chọn tệp cần tải lên");
            }

            await using var content = file.OpenReadStream();
            var attachment = await _attachmentService.UploadAsync(
                entityType, entityId, file.FileName, file.ContentType, file.Length, content, GetUserId(), IsAdmin());
            return CreatedAtAction(nameof(Download), new { id = attachment.Id }, attachment);
        }

        // Tải tệp về. Quyền xem tính theo cuộc họp/công việc chứa tệp đó.
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Download(int id)
        {
            var download = await _attachmentService.DownloadAsync(id, GetUserId(), IsAdmin());

            // Luôn tải về, không cho trình duyệt tự mở hay đoán lại loại nội dung (BR-FILE-01)
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(download.Content, download.ContentType, download.FileName);
        }

        // Xóa tệp đính kèm.
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            await _attachmentService.DeleteAsync(id, GetUserId(), IsAdmin());
            return NoContent();
        }

        // Model binding nhận cả số nguyên bất kỳ cho enum
        // Enum trong C# nhận được cả số nguyên bất kỳ (ví dụ 99) nên phải kiểm tra thủ công giá trị có nằm trong enum không.
        private static void EnsureEntityType(AttachmentEntityType entityType)
        {
            if (!Enum.IsDefined(entityType))
            {
                throw new AppException(ErrorCodes.ValidationError, "Loại đối tượng phải là Meeting hoặc Task");
            }
        }

        // Người gọi có vai trò Admin hay không, để Service mở rộng phạm vi xem/sửa.
        private bool IsAdmin() => User.IsInRole(nameof(Role.Admin));

        // Id người đang đăng nhập nằm trong claim "sub" của JWT. Claim thiếu hoặc không phải số thì coi như chưa đăng nhập (401).
        private int GetUserId()
        {
            return int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
                ? userId
                : throw new AppException(ErrorCodes.Unauthorized);
        }
    }
}
