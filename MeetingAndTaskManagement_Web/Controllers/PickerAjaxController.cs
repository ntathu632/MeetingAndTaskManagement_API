using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Availability;
using MeetingAndTaskManagement_Contracts.DTO.Tasks;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Web.Models.Meetings;
using MeetingAndTaskManagement_Web.Models.Tasks;
using MeetingAndTaskManagement_Web.ApiClients;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_Web.Controllers
{
    // SRS 9.3: dữ liệu cho _UserPicker (tìm người, danh sách phòng ban)
    public class PickerAjaxController : Controller
    {
        private const int ResultCount = 10;

        private readonly ApiClient _apiClient;

        public PickerAjaxController(ApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        // Tìm người cho ô chọn người tham dự. Có truyền khung giờ (start, end) thì kèm chữ "Đang bận" cho người trùng lịch; excludeId bỏ qua chính cuộc họp đang sửa
        [HttpGet("/ajax/users/search")]
        public async Task<IActionResult> SearchUsers(string? keyword, DateTimeOffset? start, DateTimeOffset? end, int? excludeId)
        {
            var query = new Dictionary<string, string?>
            {
                ["keyword"] = keyword?.Trim(),
                ["pageSize"] = ResultCount.ToString()
            };
            var url = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString("users",
                query.Where(p => !string.IsNullOrWhiteSpace(p.Value)).ToDictionary(p => p.Key, p => p.Value));
            var result = await _apiClient.GetAsync<PagedResultDTO<UserDTO>>(url);
            // BR-MTG-04a: có khung giờ thì kèm trạng thái đang bận ở cuộc họp khác
            var conflicts = await FindConflictsAsync(result.Items.Select(u => u.Id), start, end, excludeId);

            return Json(result.Items.Select(u => new
            {
                id = u.Id,
                fullName = u.FullName,
                detail = string.Join(" · ", new[] { u.Position, u.DepartmentName, u.Email }.Where(s => !string.IsNullOrWhiteSpace(s))),
                busy = BusyText(conflicts, u.Id)
            }));
        }

        // Thẻ nổi đếm ngược: lượt giữ phòng còn hạn của người đang đăng nhập (null nếu không có) (BR-MTG-22)
        [HttpGet("/ajax/my-hold")]
        public async Task<IActionResult> MyHold()
        {
            try
            {
                var hold = (await _apiClient.GetAsync<List<MeetingAndTaskManagement_Contracts.DTO.Meetings.MeetingHoldDTO>>("meetings/my-hold")).FirstOrDefault();
                if (hold == null)
                {
                    return Json((object?)null);
                }

                return Json(new
                {
                    id = hold.Id,
                    roomName = hold.RoomName,
                    expiresAt = DateTime.SpecifyKind(hold.HoldExpiresAt, DateTimeKind.Utc).ToString("o"),
                    url = Url.Action("Create", "Meetings", new { bookingId = hold.Id })
                });
            }
            catch (ApiException)
            {
                return Json((object?)null);
            }
        }

        // Thẻ nhắc nổi: cuộc họp sắp tới giờ (trước 15 phút) mà tôi có quyền bắt đầu (BR-MTG-23); null nếu không có
        [HttpGet("/ajax/my-start")]
        public async Task<IActionResult> MyStart()
        {
            try
            {
                var item = (await _apiClient.GetAsync<List<MeetingAndTaskManagement_Contracts.DTO.Meetings.MeetingStartReminderDTO>>("meetings/my-start")).FirstOrDefault();
                if (item == null)
                {
                    return Json((object?)null);
                }

                return Json(new
                {
                    id = item.Id,
                    title = item.Title,
                    roomName = item.RoomName,
                    canStart = item.CanStart,
                    startAt = DateTime.SpecifyKind(item.StartTime, DateTimeKind.Utc).ToString("o"),
                    cancelAt = DateTime.SpecifyKind(item.CancelAt, DateTimeKind.Utc).ToString("o"),
                    startLabel = VietnamTime.Time(item.StartTime),
                    url = Url.Action("Details", "Meetings", new { id = item.Id })
                });
            }
            catch (ApiException)
            {
                return Json((object?)null);
            }
        }

        // Lịch một ngày của phòng (giờ Việt Nam) cho form đặt phòng: các khung đã có người đặt; cuộc họp riêng tư chỉ hiện "Đã đặt" (BR-MTG-16)
        [HttpGet("/ajax/rooms/{id:int}/day")]
        public async Task<IActionResult> RoomDay(int id, DateOnly date)
        {
            try
            {
                var items = await _apiClient.GetAsync<List<MeetingAndTaskManagement_Contracts.DTO.Rooms.RoomScheduleItemDTO>>(
                    $"rooms/{id}/schedule?from={date:yyyy-MM-dd}&to={date:yyyy-MM-dd}");
                var dayStart = date.ToDateTime(TimeOnly.MinValue);
                return Json(new
                {
                    date = date.ToString("dd/MM/yyyy"),
                    items = items.OrderBy(i => i.Start).Select(i =>
                    {
                        var start = VietnamTime.FromUtc(i.Start);
                        var end = VietnamTime.FromUtc(i.End);
                        return new
                        {
                            from = start.ToString("HH:mm"),
                            to = end.ToString("HH:mm"),
                            startMin = Math.Clamp((int)(start - dayStart).TotalMinutes, 0, 1440),
                            endMin = Math.Clamp((int)(end - dayStart).TotalMinutes, 0, 1440),
                            label = i.Busy || string.IsNullOrWhiteSpace(i.Title) ? "Đã đặt" : i.Title
                        };
                    })
                });
            }
            catch (ApiException exception) when (exception.Status is StatusCodes.Status404NotFound or StatusCodes.Status400BadRequest)
            {
                return Json(new { date = date.ToString("dd/MM/yyyy"), items = Array.Empty<object>() });
            }
        }

        // Thành viên đang hoạt động của một phòng ban, kèm trạng thái bận trong khung giờ (ô chọn người theo phòng ban)
        [HttpGet("/ajax/departments/{id:int}/members")]
        public async Task<IActionResult> DepartmentMembers(int id, DateTimeOffset? start, DateTimeOffset? end, int? excludeId)
        {
            var members = await _apiClient.GetAsync<List<DepartmentMemberDTO>>($"departments/{id}/members");
            var active = members.Where(m => m.IsActive).OrderBy(m => m.FullName).ToList();
            var conflicts = await FindConflictsAsync(active.Select(m => m.Id), start, end, excludeId);

            return Json(active.Select(m => new
            {
                id = m.Id,
                fullName = m.FullName,
                detail = string.Join(" · ", new[] { m.Position, m.Email }.Where(s => !string.IsNullOrWhiteSpace(s))),
                busy = BusyText(conflicts, m.Id)
            }));
        }

        // Người đã chọn nào đang bận trong khung giờ này: { "id": "Đang bận (...)" } (chip người tham dự đổi màu khi đổi giờ họp)
        [HttpGet("/ajax/users/busy")]
        public async Task<IActionResult> BusyUsers(string? ids, DateTimeOffset? start, DateTimeOffset? end, int? excludeId)
        {
            var list = (ids ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(t => int.TryParse(t, out var n) ? n : 0).Where(n => n > 0).ToList();
            var conflicts = await FindConflictsAsync(list, start, end, excludeId);
            return Json(conflicts.ToDictionary(c => c.Key.ToString(), c => BusyText(conflicts, c.Key)!.text));
        }

        // Hỏi API những người trong danh sách đang bận trong khung giờ. Thiếu giờ, giờ sai hoặc danh sách rỗng thì khỏi gọi, trả rỗng
        private async Task<Dictionary<int, UserConflictDTO>> FindConflictsAsync(IEnumerable<int> ids, DateTimeOffset? start, DateTimeOffset? end, int? excludeId)
        {
            var list = ids.Distinct().ToList();
            if (start == null || end == null || end <= start || list.Count == 0)
            {
                return new Dictionary<int, UserConflictDTO>();
            }

            var query = new Dictionary<string, string?>
            {
                ["userIds"] = string.Join(",", list),
                ["start"] = start.Value.UtcDateTime.ToString("o"),
                ["end"] = end.Value.UtcDateTime.ToString("o"),
                ["excludeMeetingId"] = excludeId?.ToString()
            };
            var url = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString("availability/conflicts",
                query.Where(p => !string.IsNullOrWhiteSpace(p.Value)).ToDictionary(p => p.Key, p => p.Value));
            try
            {
                return (await _apiClient.GetAsync<List<UserConflictDTO>>(url)).ToDictionary(c => c.UserId);
            }
            catch (ApiException)
            {
                // Khung giờ chưa hợp lệ (ví dụ chưa nhập xong): chưa đánh dấu ai là bận
                return new Dictionary<int, UserConflictDTO>();
            }
        }

        // Gói chữ báo bận để trả JSON dạng { text }
        private sealed record BusyInfo(string text);

        // Chữ báo bận kèm khoảng giờ trùng; người không bận thì null
        private static BusyInfo? BusyText(Dictionary<int, UserConflictDTO> conflicts, int userId) =>
            conflicts.TryGetValue(userId, out var c) ? new BusyInfo($"Đang bận ({VietnamTime.Range(c.ConflictStart, c.ConflictEnd)})") : null;

        // Tìm công việc để liên kết vào cuộc họp (SRS 9.3 /ajax/tasks/search): công việc của tôi và công việc tôi giao
        [HttpGet("/ajax/tasks/search")]
        public async Task<IActionResult> SearchTasks(string? keyword)
        {
            var text = keyword?.Trim();
            if (string.IsNullOrEmpty(text) || text.Length < 2)
            {
                return Json(Array.Empty<object>());
            }

            var found = new List<TaskListItemDTO>();
            foreach (var scope in new[] { TaskListScope.Mine, TaskListScope.Assigned })
            {
                var url = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString("tasks",
                    new Dictionary<string, string?> { ["scope"] = scope.ToString(), ["keyword"] = text, ["pageSize"] = ResultCount.ToString() });
                var page = await _apiClient.GetAsync<PagedResultDTO<TaskListItemDTO>>(url);
                found.AddRange(page.Items);
            }

            return Json(found.GroupBy(t => t.Id).Select(g => g.First()).Take(ResultCount).Select(t => new
            {
                id = t.Id,
                fullName = t.Title,
                detail = $"Phụ trách: {t.Assignee.FullName} · Hạn: {TaskLabels.Date(t.DueDate)}"
            }));
        }

        // Cây phòng ban dàn phẳng, cấp con thụt vào bằng tiền tố để dễ chọn
        [HttpGet("/ajax/departments")]
        public async Task<IActionResult> Departments()
        {
            var tree = await _apiClient.GetAsync<List<DepartmentTreeNodeDTO>>("departments");
            var items = new List<object>();
            void Flatten(IEnumerable<DepartmentTreeNodeDTO> nodes, string prefix)
            {
                foreach (var node in nodes)
                {
                    items.Add(new { id = node.Id, fullName = prefix + node.Name, detail = node.Code });
                    Flatten(node.Children, prefix + "— ");
                }
            }
            Flatten(tree, string.Empty);
            return Json(items);
        }
    }
}
