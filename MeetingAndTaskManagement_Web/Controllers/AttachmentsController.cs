using MeetingAndTaskManagement_Contracts.DTO.Attachments;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Web.ApiClients;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_Web.Controllers
{
    // Tải lên, tải xuống, xóa tệp đính kèm (FR-MIN-07, FR-TSK-13); danh sách hiển thị trong partial _AttachmentList của từng trang chi tiết
    public class AttachmentsController : Controller
    {
        private const long MaxBytes = 10 * 1024 * 1024;

        private readonly ApiClient _apiClient;

        public AttachmentsController(ApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        // Tải tệp lên API cho một đối tượng (biên bản, công việc...); kiểm tra rỗng và quá 10 MB ngay tại Web cho nhanh, API kiểm tra lại
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Upload(AttachmentEntityType entityType, int entityId, IFormFile? file, string? returnUrl)
        {
            var back = SafeReturnUrl(returnUrl);
            if (file == null || file.Length == 0)
            {
                TempData[AccountController.ErrorMessageKey] = "Vui lòng chọn tệp cần tải lên";
                return LocalRedirect(back);
            }
            if (file.Length > MaxBytes)
            {
                TempData[AccountController.ErrorMessageKey] = "Tệp vượt quá dung lượng tối đa 10 MB";
                return LocalRedirect(back);
            }

            try
            {
                await using var stream = file.OpenReadStream();
                using var memory = new MemoryStream();
                await stream.CopyToAsync(memory);
                var fields = new Dictionary<string, string>
                {
                    ["entityType"] = entityType.ToString(),
                    ["entityId"] = entityId.ToString()
                };
                await _apiClient.PostFileAsync<AttachmentDTO>("attachments", fields, "file", file.FileName, file.ContentType, memory.ToArray());
                TempData[AccountController.SuccessMessageKey] = "Đã tải tệp lên";
            }
            catch (ApiException exception) when (exception.Status is StatusCodes.Status400BadRequest or StatusCodes.Status403Forbidden or StatusCodes.Status404NotFound)
            {
                TempData[AccountController.ErrorMessageKey] = exception.Status == StatusCodes.Status404NotFound
                    ? "Không tìm thấy nơi cần đính kèm tệp"
                    : exception.Problem.Detail ?? exception.Problem.Title;
            }
            return LocalRedirect(back);
        }

        // Lấy tệp từ API (cần token) rồi trả cho trình duyệt; nosniff để trình duyệt không tự đoán kiểu tệp
        [HttpGet]
        public async Task<IActionResult> Download(int id)
        {
            try
            {
                var (content, contentType, fileName) = await _apiClient.DownloadFileAsync($"attachments/{id}");
                Response.Headers["X-Content-Type-Options"] = "nosniff";
                return File(content, contentType, fileName);
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return NotFound();
            }
        }

        // Xóa tệp; 403/404 từ API đổi thành thông báo thân thiện rồi quay lại trang cũ
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, string? returnUrl)
        {
            try
            {
                await _apiClient.DeleteAsync($"attachments/{id}");
                TempData[AccountController.SuccessMessageKey] = "Đã xóa tệp";
            }
            catch (ApiException exception) when (exception.Status is StatusCodes.Status403Forbidden or StatusCodes.Status404NotFound)
            {
                TempData[AccountController.ErrorMessageKey] = exception.Status == StatusCodes.Status403Forbidden
                    ? "Bạn không có quyền xóa tệp này"
                    : "Không tìm thấy tệp";
            }
            return LocalRedirect(SafeReturnUrl(returnUrl));
        }

        // Chỉ quay lại các đường dẫn nội bộ (chống chuyển hướng ra ngoài)
        private string SafeReturnUrl(string? returnUrl)
        {
            return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : Url.Action("Index", "Home")!;
        }
    }
}
