using System.Globalization;
using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Rooms;
using MeetingAndTaskManagement_Web.ApiClients;
using MeetingAndTaskManagement_Web.Models;
using MeetingAndTaskManagement_Web.Models.Meetings;
using MeetingAndTaskManagement_Web.Models.Rooms;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace MeetingAndTaskManagement_Web.Controllers
{
    // SCR-11: danh sách phòng họp, lịch sử dụng phòng, tìm phòng trống (FR-ROOM-03, 04). Việc quản trị phòng nằm ở Area Admin
    public class RoomsController : Controller
    {
        private const int PageSize = 12;
        private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

        private readonly ApiClient _apiClient;

        public RoomsController(ApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        public async Task<IActionResult> Index([FromQuery] RoomFilterViewModel filter)
        {
            var query = new Dictionary<string, string?>
            {
                ["keyword"] = filter.Keyword,
                ["minCapacity"] = filter.MinCapacity?.ToString(),
                ["page"] = Math.Max(filter.Page, 1).ToString(),
                ["pageSize"] = PageSize.ToString()
            };
            var url = QueryHelpers.AddQueryString("rooms", query.Where(p => !string.IsNullOrWhiteSpace(p.Value)).ToDictionary(p => p.Key, p => p.Value));
            var result = await _apiClient.GetAsync<PagedResultDTO<RoomDTO>>(url);

            return View(new RoomListViewModel
            {
                Filter = filter,
                Rooms = result.Items,
                Pagination = new PaginationViewModel(result.Page, result.TotalPages, result.TotalItems, page =>
                    Url.Action(nameof(Index), new { filter.Keyword, filter.MinCapacity, page })!)
            });
        }

        // Lịch sử dụng theo tuần (thứ Hai đến Chủ nhật) của tuần chứa ngày được chọn
        public async Task<IActionResult> Schedule(int id, DateOnly? date)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow + VietnamOffset);
            var day = date ?? today;
            var weekStart = day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
            var weekEnd = weekStart.AddDays(6);

            try
            {
                var room = await _apiClient.GetAsync<RoomDTO>($"rooms/{id}");
                var items = await _apiClient.GetAsync<List<RoomScheduleItemDTO>>(
                    $"rooms/{id}/schedule?from={weekStart:yyyy-MM-dd}&to={weekEnd:yyyy-MM-dd}");

                var days = Enumerable.Range(0, 7).Select(offset =>
                {
                    var d = weekStart.AddDays(offset);
                    return new RoomScheduleDay
                    {
                        Date = d,
                        IsToday = d == today,
                        // Cuộc họp qua nửa đêm được tính vào ngày bắt đầu
                        Items = items.Where(i => DateOnly.FromDateTime(VietnamTime.FromUtc(i.Start)) == d).ToList()
                    };
                }).ToList();

                return View(new RoomScheduleViewModel { Room = room, WeekStart = weekStart, WeekEnd = weekEnd, Days = days });
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return NotFound();
            }
        }

        public async Task<IActionResult> Available([FromQuery] RoomAvailabilityFormViewModel form)
        {
            var model = new RoomAvailabilityViewModel
            {
                Form = form,
                Equipment = await _apiClient.GetAsync<List<EquipmentDTO>>("equipment")
            };

            if (form.Start == null && form.End == null)
            {
                // Lần đầu mở trang: gợi ý khung giờ gần nhất
                var start = NextHalfHour(DateTime.UtcNow + VietnamOffset);
                form.Start = start;
                form.End = start.AddHours(1);
                return View(model);
            }

            if (form.Start == null || form.End == null)
            {
                ModelState.AddModelError(string.Empty, "Vui lòng chọn cả thời gian bắt đầu và kết thúc");
                return View(model);
            }
            if (form.End <= form.Start)
            {
                ModelState.AddModelError(nameof(form.End), "Thời gian kết thúc phải sau thời gian bắt đầu");
                return View(model);
            }

            var query = new List<KeyValuePair<string, string?>>
            {
                new("start", ToUtc(form.Start.Value)),
                new("end", ToUtc(form.End.Value)),
                new("page", Math.Max(form.Page, 1).ToString()),
                new("pageSize", PageSize.ToString())
            };
            if (form.Capacity != null)
            {
                query.Add(new("capacity", form.Capacity.ToString()));
            }
            query.AddRange(form.EquipmentIds.Select(e => new KeyValuePair<string, string?>("equipmentIds", e.ToString())));
            if (!string.IsNullOrWhiteSpace(form.Location))
            {
                query.Add(new("location", form.Location));
            }

            try
            {
                var result = await _apiClient.GetAsync<PagedResultDTO<RoomDTO>>(QueryHelpers.AddQueryString("rooms/available", query));
                model.Results = result.Items;
                model.Pagination = new PaginationViewModel(result.Page, result.TotalPages, result.TotalItems, page =>
                    Url.Action(nameof(Available), new
                    {
                        Start = form.Start?.ToString("yyyy-MM-ddTHH:mm"),
                        End = form.End?.ToString("yyyy-MM-ddTHH:mm"),
                        form.Capacity,
                        form.EquipmentIds,
                        form.Location,
                        page
                    })!);
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status400BadRequest)
            {
                ModelState.AddModelError(string.Empty, exception.Problem.Errors.SelectMany(e => e.Value).FirstOrDefault() ?? exception.Problem.Detail ?? exception.Problem.Title);
            }
            return View(model);
        }

        private static string ToUtc(DateTime local) =>
            DateTime.SpecifyKind(local - VietnamOffset, DateTimeKind.Utc).ToString("yyyy-MM-ddTHH:mm:ss'Z'", CultureInfo.InvariantCulture);

        private static DateTime NextHalfHour(DateTime local)
        {
            var minutes = local.Minute < 30 ? 30 : 60;
            return new DateTime(local.Year, local.Month, local.Day, local.Hour, 0, 0).AddMinutes(minutes);
        }
    }
}
