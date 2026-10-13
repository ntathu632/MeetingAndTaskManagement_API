using System.Globalization;
using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Rooms;
using MeetingAndTaskManagement_Contracts.DTO.Meetings;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using System.Text.Json;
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

        // Đường dẫn cũ vẫn hoạt động, mọi tìm kiếm đi về cùng trang Phòng họp.
        public IActionResult Available() => Redirect(Url.Action(nameof(Index))! + Request.QueryString);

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

        // Trang tìm phòng trống theo khung giờ, sức chứa, vị trí, thiết bị; danh sách vị trí gom từ tất cả phòng để làm ô lọc
        public async Task<IActionResult> Index([FromQuery] RoomAvailabilityFormViewModel form)
        {
            var model = new RoomAvailabilityViewModel
            {
                Form = form,
                Equipment = await _apiClient.GetAsync<List<EquipmentDTO>>("equipment")
            };
            var locations = new HashSet<string>();
            for (var locationPage = 1; ; locationPage++)
            {
                var rooms = await _apiClient.GetAsync<PagedResultDTO<RoomDTO>>($"rooms?page={locationPage}&pageSize=100");
                foreach (var room in rooms.Items.Where(r => !string.IsNullOrWhiteSpace(r.Location))) { locations.Add(room.Location!); }
                if (locationPage >= rooms.TotalPages) { break; }
            }
            model.Locations = locations.OrderBy(l => l).ToList();
            if (form.Start == null && form.End == null)
            {
                var dashboard = await _apiClient.GetAsync<MeetingAndTaskManagement_Contracts.DTO.Dashboard.DashboardDTO>("dashboard");
                var now = DateTime.UtcNow;
                model.BusyRoomIds = dashboard.RoomTimelines.Where(r => r.Bookings.Any(b => b.StartTime <= now && b.EndTime > now)).Select(r => r.Id).ToHashSet();
                model.RoomDayBookings = dashboard.RoomTimelines.ToDictionary(r => r.Id, r => r.Bookings);
            }
            if (form.RoomId is int chosenRoomId)
            {
                model.SelectedRoom = await _apiClient.GetAsync<RoomDTO>($"rooms/{chosenRoomId}");
                var start = form.Start ?? NextHalfHour(DateTime.UtcNow + VietnamOffset);
                model.Booking = new RoomBookingFormViewModel
                {
                    RoomId = chosenRoomId, Room = model.SelectedRoom, StartLocal = start,
                    EndLocal = form.End ?? start.AddHours(1), ExpectedAttendees = form.Capacity,
                    EquipmentIds = form.EquipmentIds.ToList()
                };
                await LoadPendingHoldAsync(model.Booking);
                model.SelectedRoomSchedule = await _apiClient.GetAsync<List<RoomScheduleItemDTO>>(
                    $"rooms/{chosenRoomId}/schedule?from={start:yyyy-MM-dd}&to={(form.End ?? start.AddHours(1)):yyyy-MM-dd}");
            }

            if (form.Start == null && form.End == null)
            {
                var roomQuery = new List<KeyValuePair<string, string?>> {
                    new("page", Math.Max(form.Page, 1).ToString()), new("pageSize", PageSize.ToString()),
                    new("minCapacity", form.Capacity?.ToString()), new("location", form.Location), new("keyword", form.Keyword)
                }.Concat(form.EquipmentIds.Select(id => new KeyValuePair<string, string?>("equipmentIds", id.ToString())));
                var result = await _apiClient.GetAsync<PagedResultDTO<RoomDTO>>(QueryHelpers.AddQueryString("rooms", roomQuery));
                model.Results = result.Items;
                model.Pagination = new PaginationViewModel(result.Page, result.TotalPages, result.TotalItems,
                    page => QueryHelpers.AddQueryString(Url.Action(nameof(Index))!,
                        new List<KeyValuePair<string, string?>> { new("page", page.ToString()), new("Capacity", form.Capacity?.ToString()), new("Location", form.Location), new("Keyword", form.Keyword) }
                        .Concat(form.EquipmentIds.Select(id => new KeyValuePair<string, string?>("EquipmentIds", id.ToString())))));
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
            if (!ModelState.IsValid)
            {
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
                    QueryHelpers.AddQueryString(Url.Action(nameof(Index))!,
                        new List<KeyValuePair<string, string?>>
                        {
                            new("Start", form.Start?.ToString("yyyy-MM-ddTHH:mm")),
                            new("End", form.End?.ToString("yyyy-MM-ddTHH:mm")),
                            new("Capacity", form.Capacity?.ToString()), new("Location", form.Location), new("page", page.ToString())
                        }.Concat(form.EquipmentIds.Select(e => new KeyValuePair<string, string?>("EquipmentIds", e.ToString())))));
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status400BadRequest)
            {
                ModelState.AddModelError(string.Empty, exception.Problem.Errors.SelectMany(e => e.Value).FirstOrDefault() ?? exception.Problem.Detail ?? exception.Problem.Title);
            }
            return View(model);
        }

        // Nút "Đặt phòng" trên thẻ phòng mở thẳng trang form đặt phòng (không còn hiện danh sách phòng)
        [HttpGet]
        public async Task<IActionResult> Book(int roomId, DateTime? start, DateTime? end, int? capacity, string? equipmentIds)
        {
            var model = new RoomBookingFormViewModel { RoomId = roomId, ExpectedAttendees = capacity };
            try
            {
                await FillBookingRoomAsync(model);
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return NotFound();
            }
            var from = start ?? NextHalfHour(DateTime.UtcNow + VietnamOffset);
            model.StartLocal = from;
            model.EndLocal = end ?? from.AddHours(1);
            model.EquipmentIds = (equipmentIds ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(value => int.TryParse(value, out var id) ? id : 0).Where(id => id > 0).ToList();
            await LoadPendingHoldAsync(model);
            return View(model);
        }

        // Bước 1 của đặt phòng: chỉ giữ phòng (HoldForMeeting). Tiêu đề chưa bắt buộc, chưa nhập thì dùng tên tạm; thông tin cuộc họp điền ở bước hoàn tất
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Book(RoomBookingFormViewModel model)
        {
            // BR-MTG-22: bước 1 chỉ giữ phòng; tên, người tham dự... điền ở bước hoàn tất cuộc họp
            ModelState.Remove(nameof(model.Title));
            if (ModelState.IsValid)
            {
                try
                {
                    await ValidateBookingEquipmentAsync(model);
                    if (ModelState.IsValid)
                    {
                        var created = await _apiClient.PostAsync<MeetingCreatedDTO>("meetings", new CreateMeetingRequestDTO
                        {
                            IsRoomBooking = true, HoldForMeeting = true, Title = string.IsNullOrWhiteSpace(model.Title) ? "Cuộc họp (đang giữ phòng)" : model.Title, Description = model.Description,
                            StartTime = ToOffset(model.StartLocal!.Value), EndTime = ToOffset(model.EndLocal!.Value),
                            Type = MeetingType.Offline, RoomId = model.RoomId, ExpectedAttendees = model.ExpectedAttendees,
                            BookingEquipmentIds = model.EquipmentIds,
                            IsPrivate = model.IsPrivate, GuestsCanInviteOthers = false, IgnoreWarnings = model.IgnoreWarnings,
                            Participants = model.Participants.Select(p => new MeetingParticipantInputDTO { UserId = p.UserId, IsRequired = p.IsRequired }).ToList()
                        });
                        TempData[AccountController.SuccessMessageKey] = "Đã giữ phòng 30 phút. Hãy điền thông tin cuộc họp để hoàn tất.";
                        return RedirectToAction("Create", "Meetings", new { bookingId = created.Id });
                    }
                }
                catch (ApiException exception) when (AddBookingError(model, exception)) { }
            }
            await FillBookingRoomAsync(model);
            await LoadPendingHoldAsync(model);
            return View(model);
        }

        // AJAX: phòng có còn trống trong khung giờ này không. Dùng lại API kiểm tra cuộc họp, chỉ lấy cờ RoomConflict
        [HttpGet]
        public async Task<IActionResult> BookingAvailability(int roomId, DateTime start, DateTime end)
        {
            if (!ModelState.IsValid || end <= start) { return BadRequest(new { message = "Chọn thời gian kết thúc sau thời gian bắt đầu." }); }
            try
            {
                var result = await _apiClient.PostAsync<MeetingCheckResultDTO>("meetings/check", new CreateMeetingRequestDTO
                {
                    Title = "Kiểm tra phòng", IsRoomBooking = true, Type = MeetingType.Offline, RoomId = roomId,
                    StartTime = ToOffset(start), EndTime = ToOffset(end)
                });
                return Json(new { available = !result.RoomConflict });
            }
            catch (ApiException exception) when (exception.Status is 400 or 404)
            {
                return BadRequest(new { message = exception.Problem.Detail ?? exception.Problem.Title });
            }
        }

        // Chi tiết một lượt đặt phòng; lượt này phải là đặt phòng, không thì 404. ETag lưu vào ViewData cho nút hủy
        public async Task<IActionResult> Booking(int id)
        {
            var result = await _apiClient.GetWithETagAsync<MeetingDTO>($"meetings/{id}");
            if (!result.Value.IsRoomBooking) { return NotFound(); }
            ViewData["ETag"] = result.ETag;
            return View(result.Value);
        }

        // Danh sách các lượt đặt phòng do tôi tổ chức, có phân trang
        public async Task<IActionResult> Bookings(int page = 1)
        {
            var result = await _apiClient.GetAsync<PagedResultDTO<MeetingListItemDTO>>(
                $"meetings?isRoomBooking=true&scope=Organized&page={Math.Max(1, page)}&pageSize={PageSize}");
            ViewData["Pagination"] = new PaginationViewModel(result.Page, result.TotalPages, result.TotalItems,
                currentPage => Url.Action(nameof(Bookings), new { page = currentPage })!);
            return View(result);
        }

        // Mở form sửa lượt đặt, dùng lại view của form đặt phòng. Không có quyền sửa thì Forbid
        [HttpGet]
        public async Task<IActionResult> EditBooking(int id)
        {
            var result = await _apiClient.GetWithETagAsync<MeetingDTO>($"meetings/{id}");
            var booking = result.Value;
            if (!booking.IsRoomBooking) { return NotFound(); }
            if (!booking.AllowedActions.Contains(MeetingActions.Edit)) { return Forbid(); }
            var model = new RoomBookingFormViewModel
            {
                Id = id, ETag = result.ETag, RoomId = booking.RoomId, Title = booking.Title, Description = booking.Description,
                StartLocal = VietnamTime.FromUtc(booking.StartTime), EndLocal = VietnamTime.FromUtc(booking.EndTime),
                ExpectedAttendees = booking.ExpectedAttendees, IsPrivate = booking.IsPrivate
            };
            await FillBookingRoomAsync(model);
            await FillBookingOptionsAsync(model);
            return View("Book", model);
        }

        // Lưu sửa lượt đặt phòng; người chủ trì giữ nguyên người tổ chức hiện tại
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditBooking(int id, RoomBookingFormViewModel model)
        {
            model.Id = id;
            var current = await _apiClient.GetAsync<MeetingDTO>($"meetings/{id}");
            if (!current.IsRoomBooking) { return NotFound(); }
            if (!current.AllowedActions.Contains(MeetingActions.Edit)) { return Forbid(); }
            if (ModelState.IsValid)
            {
                try
                {
                    await _apiClient.PutAsync<MeetingDTO>($"meetings/{id}", new UpdateMeetingRequestDTO
                    {
                        Title = model.Title, Description = model.Description, Type = MeetingType.Offline, RoomId = model.RoomId,
                        StartTime = ToOffset(model.StartLocal!.Value), EndTime = ToOffset(model.EndLocal!.Value),
                        ChairId = current.Organizer.Id, ExpectedAttendees = model.ExpectedAttendees,
                        IsPrivate = model.IsPrivate, GuestsCanInviteOthers = false, IgnoreWarnings = model.IgnoreWarnings
                    }, model.ETag ?? string.Empty);
                    TempData[AccountController.SuccessMessageKey] = "Đã cập nhật lượt đặt phòng";
                    return RedirectToAction(nameof(Booking), new { id });
                }
                catch (ApiException exception) when (AddBookingError(model, exception)) { }
            }
            await FillBookingRoomAsync(model);
            await FillBookingOptionsAsync(model);
            return View("Book", model);
        }

        // Người được mời phản hồi (tham dự, từ chối...) lượt đặt phòng
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RespondBooking(int id, ParticipantResponse response)
        {
            var booking = await _apiClient.GetAsync<MeetingDTO>($"meetings/{id}");
            if (!booking.IsRoomBooking) { return NotFound(); }
            if (!booking.AllowedActions.Contains(MeetingActions.Respond)) { return Forbid(); }
            await _apiClient.PutAsync($"meetings/{id}/response", new RespondToMeetingRequestDTO { Response = response });
            TempData[AccountController.SuccessMessageKey] = "Đã cập nhật phản hồi";
            return RedirectToAction(nameof(Booking), new { id });
        }

        // Hủy lượt đặt và trả phòng, bắt buộc có lý do và ETag; xung đột phiên bản thì báo xem lại trước khi hủy
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelBooking(int id, string eTag, string reason)
        {
            var booking = await _apiClient.GetAsync<MeetingDTO>($"meetings/{id}");
            if (!booking.IsRoomBooking) { return NotFound(); }
            if (!booking.AllowedActions.Contains(MeetingActions.Cancel)) { return Forbid(); }
            try
            {
                await _apiClient.PostAsync<MeetingDTO>($"meetings/{id}/cancel", new CancelMeetingRequestDTO { Reason = reason }, eTag);
                TempData[AccountController.SuccessMessageKey] = "Đã hủy lượt đặt và trả phòng";
            }
            catch (ApiException exception) when (exception.Status is 400 or 409 or 412 or 428)
            {
                TempData[AccountController.ErrorMessageKey] = exception.Code == ErrorCodes.ConcurrencyConflict
                    ? "Lượt đặt vừa được cập nhật. Vui lòng kiểm tra lại trước khi hủy."
                    : exception.Problem.Detail ?? "Không thể hủy lượt đặt. Vui lòng kiểm tra lý do và thử lại.";
            }
            return RedirectToAction(nameof(Booking), new { id });
        }

        // Lượt giữ phòng còn hạn của người đang đăng nhập (nếu có)
        private async Task LoadPendingHoldAsync(RoomBookingFormViewModel model)
        {
            try
            {
                model.PendingHold = (await _apiClient.GetAsync<List<MeetingHoldDTO>>("meetings/my-hold")).FirstOrDefault();
            }
            catch (ApiException)
            {
                model.PendingHold = null;
            }
        }

        // Nạp thông tin phòng đang chọn (kèm danh sách thiết bị)
        private async Task FillBookingRoomAsync(RoomBookingFormViewModel model)
        {
            if (model.RoomId is int id) { model.Room = await _apiClient.GetAsync<RoomDTO>($"rooms/{id}"); }
        }

        // Nạp danh sách phòng cho ô chọn phòng
        private async Task FillBookingOptionsAsync(RoomBookingFormViewModel model)
        {
            var rooms = await _apiClient.GetAsync<PagedResultDTO<RoomDTO>>("rooms?pageSize=100");
            model.RoomOptions = rooms.Items;
        }

        // Thiết bị đã chọn phải còn thuộc phòng và còn hoạt động; admin có thể đã đổi giữa lúc mở form và lúc lưu
        private async Task ValidateBookingEquipmentAsync(RoomBookingFormViewModel model)
        {
            await FillBookingRoomAsync(model);
            if (model.EquipmentIds.Any(id => !model.Room!.Equipment.Any(e => e.Id == id && e.IsActive)))
            {
                ModelState.AddModelError(string.Empty, "Thiết bị của phòng đã thay đổi. Hãy chọn lại phòng phù hợp.");
            }
        }

        // Đổi lỗi nghiệp vụ của API (cảnh báo, đang giữ phòng khác, người bận, xung đột...) thành lỗi trên form. Trả false khi không phải loại lỗi này để bộ lọc chung xử lý
        private bool AddBookingError(RoomBookingFormViewModel model, ApiException exception)
        {
            if (exception.Status is not (400 or 409 or 412 or 428)) { return false; }
            if (exception.Code == ErrorCodes.MeetingWarnings)
            {
                model.Warnings = ReadExtension<MeetingWarningDTO>(exception, "warnings");
                model.IgnoreWarnings = false;
                ModelState.Remove(nameof(model.IgnoreWarnings));
            }
            else if (exception.Code == ErrorCodes.HoldPending)
            {
                // Khung "Bạn có phòng chưa hoàn tất" hiện ở đầu form (PendingHold nạp lại sau khi xử lý lỗi)
                ModelState.AddModelError(string.Empty, "Bạn có phòng chưa hoàn tất. Hãy hoàn tất cuộc họp hoặc hủy lượt giữ phòng đó trước khi đặt phòng khác.");
            }
            else if (exception.Code == ErrorCodes.ParticipantBusy)
            {
                var busy = ReadExtension<MeetingWarningDTO>(exception, "warnings");
                ModelState.AddModelError(string.Empty, "Có người được mời đang bận ở cuộc họp khác: " + MeetingLabels.BusyPeople(busy));
            }
            else if (exception.Code == ErrorCodes.RoomConflict)
            {
                model.SuggestedRooms = ReadExtension<SuggestedRoomDTO>(exception, "suggestedRooms");
                ModelState.AddModelError(string.Empty, "Phòng vừa được đặt trong khoảng giờ này. Hãy chọn phòng khác hoặc đổi thời gian.");
            }
            else if (exception.Code == ErrorCodes.ConcurrencyConflict)
            {
                ModelState.AddModelError(string.Empty, "Lượt đặt vừa được cập nhật. Tải lại trang trước khi lưu để tránh ghi đè.");
            }
            else
            {
                ModelState.AddModelError(string.Empty, exception.Problem.Errors.Values.SelectMany(errors => errors).FirstOrDefault()
                    ?? exception.Problem.Detail ?? "Thông tin đặt phòng chưa hợp lệ.");
            }
            return true;
        }

        private static List<T> ReadExtension<T>(ApiException exception, string name) =>
            exception.Problem.Extensions.TryGetValue(name, out var element)
                ? JsonSerializer.Deserialize<List<T>>(element.GetRawText(), new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? new()
                : new();

        private static DateTimeOffset ToOffset(DateTime local) => new(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), VietnamOffset);

        // Giờ Việt Nam (người dùng nhập) sang chuỗi UTC dạng ISO, vì API lưu giờ UTC
        private static string ToUtc(DateTime local) =>
            DateTime.SpecifyKind(local - VietnamOffset, DateTimeKind.Utc).ToString("yyyy-MM-ddTHH:mm:ss'Z'", CultureInfo.InvariantCulture);

        // Làm tròn lên mốc :00 hoặc :30 kế tiếp, làm giờ bắt đầu mặc định
        private static DateTime NextHalfHour(DateTime local)
        {
            var minutes = local.Minute < 30 ? 30 : 60;
            return new DateTime(local.Year, local.Month, local.Day, local.Hour, 0, 0).AddMinutes(minutes);
        }
    }
}
