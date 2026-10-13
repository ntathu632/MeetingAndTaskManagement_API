using MeetingAndTaskManagement_Contracts.DTO.Meetings;
using MeetingAndTaskManagement_Contracts.DTO.Minutes;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using MeetingAndTaskManagement_Web.ApiClients;
using MeetingAndTaskManagement_Web.Models.Minutes;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_Web.Controllers
{
    // SCR-10: soạn ghi chú / biên bản khi Đang họp (FR-MIN-01). Chủ trì và thư ký soạn; ai xem được cuộc họp thì xem biên bản ở trang chi tiết
    public class MinutesController : Controller
    {
        private readonly ApiClient _apiClient;

        public MinutesController(ApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        // Mở form soạn biên bản. Chỉ chủ trì hoặc thư ký soạn được. Lấy kèm ETag; biên bản chưa có thì form để trống và ETag rỗng
        [HttpGet]
        public async Task<IActionResult> Edit(int meetingId)
        {
            try
            {
                var meeting = await _apiClient.GetAsync<MeetingDTO>($"meetings/{meetingId}");
                if (!meeting.AllowedActions.Contains(MeetingActions.EditMinutes))
                {
                    TempData[AccountController.ErrorMessageKey] = "Bạn không thể soạn biên bản lúc này. Chỉ chủ trì hoặc thư ký soạn được, khi cuộc họp đang diễn ra.";
                    return RedirectToAction("Details", "Meetings", new { id = meetingId });
                }

                var minutes = await _apiClient.GetWithETagAsync<MinutesDTO>($"meetings/{meetingId}/minutes");
                return View(new MinutesEditViewModel
                {
                    MeetingId = meetingId,
                    MeetingTitle = meeting.Title,
                    ETag = minutes.ETag,
                    Content = minutes.Value.Content,
                    Conclusion = minutes.Value.Conclusion
                });
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return NotFound();
            }
        }

        // FR-MIN-06: tải biên bản dạng PDF; ai xem được cuộc họp thì tải được (API kiểm tra)
        [HttpGet]
        public async Task<IActionResult> Pdf(int meetingId)
        {
            try
            {
                var file = await _apiClient.DownloadFileAsync($"meetings/{meetingId}/minutes/pdf");
                return File(file.Content, file.ContentType, file.FileName);
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return NotFound();
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status400BadRequest)
            {
                TempData[AccountController.ErrorMessageKey] = "Cuộc họp chưa bắt đầu nên chưa xuất được biên bản.";
                return RedirectToAction("Details", "Meetings", new { id = meetingId });
            }
        }

        // Lưu biên bản. ETag rỗng nghĩa là biên bản đầu tiên (gửi If-None-Match: *, nếu có người tạo trước thì API báo xung đột); có ETag thì gửi If-Match như các form sửa khác
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int meetingId, MinutesEditViewModel model)
        {
            model.MeetingId = meetingId;
            if (ModelState.IsValid)
            {
                var request = new SaveMinutesRequestDTO { Content = model.Content, Conclusion = model.Conclusion };
                try
                {
                    if (string.IsNullOrEmpty(model.ETag))
                    {
                        await _apiClient.PutIfNoneMatchAsync<MinutesDTO>($"meetings/{meetingId}/minutes", request);
                    }
                    else
                    {
                        await _apiClient.PutAsync<MinutesDTO>($"meetings/{meetingId}/minutes", request, model.ETag);
                    }
                    TempData[AccountController.SuccessMessageKey] = "Đã lưu biên bản";
                    return RedirectToAction(nameof(Edit), new { meetingId });
                }
                catch (ApiException exception) when (exception.Code == ErrorCodes.ConcurrencyConflict)
                {
                    // Giữ nội dung đang soạn, nạp phiên bản mới nhất để lần lưu sau dùng ETag mới và người soạn tự gộp
                    var latest = await _apiClient.GetWithETagAsync<MinutesDTO>($"meetings/{meetingId}/minutes");
                    model.ETag = latest.ETag;
                    model.LatestFromServer = latest.Value;
                    ModelState.Remove(nameof(model.ETag));
                    ModelState.AddModelError(string.Empty, "Biên bản vừa được người khác lưu. Nội dung bạn đang soạn vẫn được giữ lại; hãy đối chiếu với bản mới nhất bên dưới rồi lưu lại.");
                }
                catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
                {
                    return NotFound();
                }
                catch (ApiException exception) when (exception.Status is StatusCodes.Status400BadRequest or StatusCodes.Status403Forbidden or StatusCodes.Status409Conflict)
                {
                    ModelState.AddModelError(string.Empty, exception.Problem.Errors.SelectMany(e => e.Value).FirstOrDefault()
                        ?? exception.Problem.Detail ?? exception.Problem.Title);
                }
            }

            model.MeetingTitle = (await _apiClient.GetAsync<MeetingDTO>($"meetings/{meetingId}")).Title;
            return View(model);
        }
    }
}
