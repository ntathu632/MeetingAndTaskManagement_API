using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Meetings;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Web.ApiClients;
using MeetingAndTaskManagement_Web.Models;
using MeetingAndTaskManagement_Web.Models.Meetings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace MeetingAndTaskManagement_Web.Controllers
{
    // SCR-07: danh sách cuộc họp (FR-MTG-10, 12)
    public class MeetingsController : Controller
    {
        private const int PageSize = 20;

        private readonly ApiClient _apiClient;

        public MeetingsController(ApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        public async Task<IActionResult> Index([FromQuery] MeetingFilterViewModel filter)
        {
            var isAdmin = User.IsInRole("Admin");
            // Chỉ Admin có phạm vi "Tất cả"; người khác gõ tay vào đường dẫn thì quay về "Sắp tới" thay vì nhận lỗi 403
            if (filter.Scope == MeetingListScope.All && !isAdmin)
            {
                filter.Scope = MeetingListScope.Upcoming;
            }

            var query = new Dictionary<string, string?>
            {
                ["scope"] = filter.Scope.ToString(),
                ["keyword"] = filter.Keyword,
                ["status"] = filter.Status?.ToString(),
                ["from"] = filter.From?.ToString("yyyy-MM-dd"),
                ["to"] = filter.To?.ToString("yyyy-MM-dd"),
                ["page"] = Math.Max(filter.Page, 1).ToString(),
                ["pageSize"] = PageSize.ToString()
            };
            var url = QueryHelpers.AddQueryString("meetings",
                query.Where(p => !string.IsNullOrWhiteSpace(p.Value)).ToDictionary(p => p.Key, p => p.Value));
            var result = await _apiClient.GetAsync<PagedResultDTO<MeetingListItemDTO>>(url);

            return View(new MeetingListViewModel
            {
                Filter = filter,
                Meetings = result.Items,
                IsAdmin = isAdmin,
                Pagination = new PaginationViewModel(result.Page, result.TotalPages, result.TotalItems, page =>
                    Url.Action(nameof(Index), new { filter.Scope, filter.Keyword, filter.Status, filter.From, filter.To, page })!)
            });
        }

        // SCR-09: chi tiết cuộc họp (FR-MTG-11); bản chỉ xem
        public async Task<IActionResult> Details(int id)
        {
            try
            {
                var meeting = await _apiClient.GetAsync<MeetingDTO>($"meetings/{id}");
                return View(meeting);
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return NotFound();
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status403Forbidden)
            {
                return StatusCode(StatusCodes.Status403Forbidden);
            }
        }

        // FR-MTG-06: người được mời phản hồi Tham gia / Từ chối / Chưa chắc
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Respond(int id, ParticipantResponse? response, string? comment)
        {
            try
            {
                await _apiClient.PutAsync($"meetings/{id}/response", new RespondToMeetingRequestDTO { Response = response, Comment = comment });
                TempData[AccountController.SuccessMessageKey] = "Đã gửi phản hồi của bạn";
            }
            catch (ApiException exception) when (exception.Status is StatusCodes.Status400BadRequest or StatusCodes.Status409Conflict)
            {
                // Lỗi nhập liệu hoặc cuộc họp đã kết thúc/hủy: báo trên trang chi tiết thay vì trang lỗi
                var firstError = exception.Problem.Errors.SelectMany(e => e.Value).FirstOrDefault();
                TempData[AccountController.ErrorMessageKey] = firstError ?? exception.Problem.Detail ?? exception.Problem.Title;
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return NotFound();
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status403Forbidden)
            {
                return StatusCode(StatusCodes.Status403Forbidden);
            }

            return RedirectToAction(nameof(Details), new { id });
        }
    }
}
