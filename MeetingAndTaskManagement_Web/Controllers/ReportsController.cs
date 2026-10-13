using MeetingAndTaskManagement_Contracts.DTO.Reports;
using MeetingAndTaskManagement_Contracts.Errors;
using MeetingAndTaskManagement_Web.ApiClients;
using MeetingAndTaskManagement_Web.Models.Reports;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_Web.Controllers
{
    // SCR-21, 22, 31: báo cáo công việc, cuộc họp theo phòng ban, sử dụng phòng (FR-RPT-02, 03, 05). Phạm vi xem do API quyết định (BR-RPT-03)
    public class ReportsController : Controller
    {
        // BR-GEN-01: giờ Việt Nam (UTC+7)
        private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

        private readonly ApiClient _apiClient;

        public ReportsController(ApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        // Báo cáo công việc theo nhóm (mặc định theo phòng ban) trong khoảng ngày chọn
        public async Task<IActionResult> Tasks(string? groupBy, DateOnly? from, DateOnly? to)
        {
            var (start, end) = ResolveRange(from, to);
            var group = string.IsNullOrWhiteSpace(groupBy) ? TaskReportGroupBy.Department : groupBy;
            return await ShowAsync(async () => ReportView("Tasks", new TaskReportViewModel
            {
                GroupBy = group,
                From = start,
                To = end,
                Report = await _apiClient.GetAsync<TaskReportDTO>($"reports/tasks?groupBy={group}&from={Format(start)}&to={Format(end)}")
            }));
        }

        // Báo cáo cuộc họp trong khoảng ngày chọn
        public async Task<IActionResult> Meetings(DateOnly? from, DateOnly? to)
        {
            var (start, end) = ResolveRange(from, to);
            return await ShowAsync(async () => ReportView("Meetings", new MeetingReportViewModel
            {
                From = start,
                To = end,
                Report = await _apiClient.GetAsync<MeetingReportDTO>($"reports/meetings?from={Format(start)}&to={Format(end)}")
            }));
        }

        // Báo cáo sử dụng phòng họp trong khoảng ngày chọn
        public async Task<IActionResult> Rooms(DateOnly? from, DateOnly? to)
        {
            var (start, end) = ResolveRange(from, to);
            return await ShowAsync(async () => ReportView("Rooms", new RoomReportViewModel
            {
                From = start,
                To = end,
                Report = await _apiClient.GetAsync<RoomReportDTO>($"reports/rooms?from={Format(start)}&to={Format(end)}")
            }));
        }

        // FR-RPT-04: xuất Excel cùng tham số với báo cáo đang xem; API kiểm tra phạm vi xem như màn hình
        [HttpGet]
        public async Task<IActionResult> Export(string report, string? groupBy, DateOnly? from, DateOnly? to)
        {
            var (start, end) = ResolveRange(from, to);
            var range = $"from={Format(start)}&to={Format(end)}";
            var url = report switch
            {
                "Tasks" => $"reports/tasks/export?groupBy={(string.IsNullOrWhiteSpace(groupBy) ? TaskReportGroupBy.Department : groupBy)}&{range}",
                "Meetings" => $"reports/meetings/export?{range}",
                "Rooms" => $"reports/rooms/export?{range}",
                _ => null
            };
            if (url == null)
            {
                return NotFound();
            }

            try
            {
                var file = await _apiClient.DownloadFileAsync(url);
                return File(file.Content, file.ContentType, file.FileName);
            }
            catch (ApiException exception) when (exception.Code == ErrorCodes.Forbidden)
            {
                return StatusCode(StatusCodes.Status403Forbidden);
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status400BadRequest)
            {
                TempData[AccountController.ErrorMessageKey] = exception.Problem.Detail ?? exception.Problem.Title;
                return RedirectToAction(report, new { groupBy, from, to });
            }
        }

        // Admin có khu quản trị riêng nên dùng bản giao diện trong khu quản trị; các vai trò khác dùng giao diện người dùng
        private IActionResult ReportView(string name, object model)
        {
            return User.IsInRole("Admin")
                ? View($"~/Areas/Admin/Views/Reports/{name}.cshtml", model)
                : View(name, model);
        }

        // 403 (không thuộc phạm vi xem) → trang lỗi chung SCR-29; 400 (khoảng ngày sai) → báo ngay trên trang
        private async Task<IActionResult> ShowAsync(Func<Task<IActionResult>> show)
        {
            try
            {
                return await show();
            }
            catch (ApiException exception) when (exception.Code == ErrorCodes.Forbidden)
            {
                return StatusCode(StatusCodes.Status403Forbidden);
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status400BadRequest)
            {
                TempData[AccountController.ErrorMessageKey] = exception.Problem.Detail ?? exception.Problem.Title;
                return RedirectToAction(ControllerContext.ActionDescriptor.ActionName);
            }
        }

        // Mặc định: từ ngày đầu tới ngày cuối của tháng hiện tại
        private static (DateOnly From, DateOnly To) ResolveRange(DateOnly? from, DateOnly? to)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow + VietnamOffset);
            var first = new DateOnly(today.Year, today.Month, 1);
            return (from ?? first, to ?? first.AddMonths(1).AddDays(-1));
        }

        // Ngày dạng yyyy-MM-dd để nối vào query gửi API
        private static string Format(DateOnly date) => date.ToString("yyyy-MM-dd");
    }
}
