using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Attachments;
using MeetingAndTaskManagement_Contracts.DTO.Meetings;
using MeetingAndTaskManagement_Contracts.DTO.Minutes;
using MeetingAndTaskManagement_Contracts.DTO.Rooms;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using MeetingAndTaskManagement_Web.ApiClients;
using MeetingAndTaskManagement_Web.Models;
using MeetingAndTaskManagement_Web.Models.Attachments;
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

        // Danh sách cuộc họp theo phạm vi (lời mời, của tôi...), có lọc và phân trang. Chỉ Admin có phạm vi "Tất cả", người khác bị đưa về danh sách lời mời
        public async Task<IActionResult> Index([FromQuery] MeetingFilterViewModel filter)
        {
            var isAdmin = User.IsInRole("Admin");
            if (filter.Scope == MeetingListScope.Upcoming) { filter.Scope = MeetingListScope.Invited; }
            // Chỉ Admin có phạm vi "Tất cả"; người khác quay về danh sách lời mời.
            if (filter.Scope == MeetingListScope.All && !isAdmin)
            {
                filter.Scope = MeetingListScope.Invited;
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
                var result = await _apiClient.GetWithETagAsync<MeetingDTO>($"meetings/{id}");
                if (result.Value.IsRoomBooking) { return RedirectToAction("Booking", "Rooms", new { id }); }
                ViewData["ETag"] = result.ETag;
                ViewData["Attachments"] = await LoadAttachmentsAsync(id);
                ViewData["Minutes"] = await LoadMinutesAsync(id);
                ViewData["MeetingTasks"] = await LoadMeetingTasksAsync(id);
                return View(result.Value);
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

        // ---------- SCR-08: tạo / sửa cuộc họp (FR-MTG-01, 02, 03, 05, 07, 18, 20, 21) ----------

        // start / end / roomId điền sẵn từ lịch (FR-CAL-04) hoặc từ trang tìm phòng trống (FR-ROOM-04); giờ Việt Nam
        [HttpGet]
        public async Task<IActionResult> Create(DateTime? start, DateTime? end, int? roomId, int? bookingId, bool direct = false)
        {
            // BR-MTG-22: mở từ lượt giữ phòng (đặt phòng trước, rồi hoàn tất thông tin cuộc họp)
            if (bookingId is int holdId)
            {
                var holdModel = new MeetingFormViewModel { BookingId = holdId, Type = MeetingType.Offline };
                if (!await FillHoldAsync(holdModel)) { return RedirectToAction("Index", "Rooms"); }
                await FillRoomOptionsAsync(holdModel);
                await FillOrganizerAsync(holdModel);
                return View(holdModel);
            }

            // Họp trực tiếp tại công ty: chọn phòng trước (giữ phòng 30 phút), sau đó mới điền thông tin cuộc họp.
            // Form tạo trực tiếp cũ chỉ còn mở bằng ?direct=true (không có đường dẫn trên giao diện)
            if (!direct)
            {
                TempData[AccountController.SuccessMessageKey] = "Hãy chọn phòng trống và giữ phòng trước, sau đó điền thông tin cuộc họp.";
                return RedirectToAction("Index", "Rooms", new
                {
                    Start = start?.ToString("yyyy-MM-ddTHH:mm"),
                    End = end?.ToString("yyyy-MM-ddTHH:mm"),
                    RoomId = roomId
                });
            }

            var from = start ?? NextHalfHour(DateTime.UtcNow.AddHours(VietnamOffsetHours));
            var to = end is { } e && e > from ? e : from.AddHours(1);
            var model = new MeetingFormViewModel { StartLocal = from, EndLocal = to, RoomId = roomId };
            await FillRoomOptionsAsync(model);
            await FillOrganizerAsync(model);
            return View(model);
        }

        // Lưu cuộc họp. Nếu form đi từ một phòng đang giữ chỗ (BookingId) thì hoàn tất bản giữ chỗ đó thay vì tạo mới, để không phải đặt phòng hai lần
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(MeetingFormViewModel model)
        {
            ValidateTimes(model);
            if (ModelState.IsValid)
            {
                try
                {
                    var created = model.BookingId is int holdId
                        ? await _apiClient.PostAsync<MeetingCreatedDTO>($"meetings/{holdId}/complete", ToCreateRequest(model))
                        : await _apiClient.PostAsync<MeetingCreatedDTO>("meetings", ToCreateRequest(model));
                    TempData[AccountController.SuccessMessageKey] = created.Status == MeetingStatus.Draft ? "Đã lưu nháp cuộc họp"
                        : created.OccurrenceCount > 1 ? $"Đã tạo chuỗi {created.OccurrenceCount} cuộc họp và gửi lời mời" : "Đã gửi lời mời họp";
                    return RedirectToAction(nameof(Details), new { id = created.Id });
                }
                catch (ApiException exception) when (exception.Code == ErrorCodes.RoomHoldExpired)
                {
                    TempData[AccountController.ErrorMessageKey] = "Đã hết thời gian giữ phòng nên phòng đã được nhả. Hãy đặt lại phòng.";
                    return RedirectToAction("Index", "Rooms");
                }
                catch (ApiException exception) when (TryAddMeetingError(model, exception))
                {
                    // Lỗi đã nằm trong model / ModelState, hiển thị lại form
                }
            }

            if (model.BookingId != null && !await FillHoldAsync(model)) { return RedirectToAction("Index", "Rooms"); }
            await FillRoomOptionsAsync(model);
            await FillOrganizerAsync(model);
            return View(model);
        }

        // Nạp thông tin lượt giữ phòng vào form hoàn tất cuộc họp; false (kèm thông báo) khi lượt giữ không còn hiệu lực
        private async Task<bool> FillHoldAsync(MeetingFormViewModel model)
        {
            MeetingDTO booking;
            try
            {
                booking = await _apiClient.GetAsync<MeetingDTO>($"meetings/{model.BookingId}");
            }
            catch (ApiException exception) when (exception.Status is StatusCodes.Status404NotFound or StatusCodes.Status403Forbidden)
            {
                TempData[AccountController.ErrorMessageKey] = "Không tìm thấy lượt giữ phòng này.";
                return false;
            }

            if (!booking.IsRoomBooking || booking.HoldExpiresAt is not { } expires || booking.Status != MeetingStatus.Scheduled || expires <= DateTime.UtcNow)
            {
                TempData[AccountController.ErrorMessageKey] = "Lượt giữ phòng đã hết hạn hoặc không còn hiệu lực. Hãy đặt lại phòng.";
                return false;
            }

            model.HoldExpiresAtUtc = DateTime.SpecifyKind(expires, DateTimeKind.Utc);
            model.BookingRoomName = booking.RoomName;
            model.RoomId = booking.RoomId;
            model.Type = MeetingType.Offline;
            model.StartLocal = booking.StartTime.AddHours(VietnamOffsetHours);
            model.EndLocal = booking.EndTime.AddHours(VietnamOffsetHours);
            return true;
        }

        // Hủy giữ phòng sớm: trả phòng ngay (BR-MTG-22)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelHold(int bookingId)
        {
            try
            {
                var current = await _apiClient.GetWithETagAsync<MeetingDTO>($"meetings/{bookingId}");
                await _apiClient.PostAsync<MeetingDTO>($"meetings/{bookingId}/cancel",
                    new CancelMeetingRequestDTO { Reason = "Hủy giữ phòng trước khi hoàn tất cuộc họp" }, current.ETag ?? string.Empty);
                TempData[AccountController.SuccessMessageKey] = "Đã hủy giữ phòng, phòng đã được trả";
            }
            catch (ApiException exception) when (exception.Status is StatusCodes.Status404NotFound or StatusCodes.Status403Forbidden
                or StatusCodes.Status409Conflict or StatusCodes.Status412PreconditionFailed or StatusCodes.Status400BadRequest)
            {
                TempData[AccountController.ErrorMessageKey] = "Không hủy được lượt giữ phòng (có thể đã hết hạn hoặc đã được xử lý).";
            }
            return RedirectToAction("Index", "Rooms");
        }

        // Người đang tạo cuộc họp: dùng để báo bận và làm lựa chọn đầu tiên trong ô Chủ trì / Thư ký
        private async Task FillOrganizerAsync(MeetingFormViewModel model)
        {
            try
            {
                var me = await _apiClient.GetAsync<MeetingAndTaskManagement_Contracts.DTO.Auth.CurrentUserDTO>("auth/me");
                model.OrganizerId = me.Id;
                model.OrganizerName = me.FullName;
            }
            catch (ApiException)
            {
                model.OrganizerId = null;
            }
        }

        // Id người đang đăng nhập lấy từ API; lỗi thì trả null để trang vẫn mở được
        private async Task<int?> CurrentUserIdAsync()
        {
            try
            {
                return (await _apiClient.GetAsync<MeetingAndTaskManagement_Contracts.DTO.Auth.CurrentUserDTO>("auth/me")).Id;
            }
            catch (ApiException)
            {
                return null;
            }
        }

        // Mở form sửa. Lấy kèm ETag để lúc lưu gửi lại, API dùng nó phát hiện người khác đã sửa trước. Bản giữ phòng chuyển sang trang sửa đặt phòng, người không có quyền sửa quay về trang chi tiết
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            try
            {
                var result = await _apiClient.GetWithETagAsync<MeetingDTO>($"meetings/{id}");
                var meeting = result.Value;
                if (meeting.IsRoomBooking) { return RedirectToAction("EditBooking", "Rooms", new { id }); }
                if (!meeting.AllowedActions.Contains(MeetingActions.Edit))
                {
                    TempData[AccountController.ErrorMessageKey] = "Bạn không thể sửa cuộc họp này";
                    return RedirectToAction(nameof(Details), new { id });
                }

                var model = new MeetingFormViewModel
                {
                    Id = meeting.Id,
                    SeriesId = meeting.SeriesId,
                    ETag = result.ETag,
                    Title = meeting.Title,
                    Description = meeting.Description,
                    StartLocal = VietnamTime.FromUtc(meeting.StartTime),
                    EndLocal = VietnamTime.FromUtc(meeting.EndTime),
                    Type = meeting.Type,
                    RoomId = meeting.RoomId,
                    OnlineLink = meeting.OnlineLink,
                    ChairId = meeting.Chair.Id,
                    ChairName = meeting.Chair.FullName,
                    SecretaryId = meeting.Secretary?.Id,
                    SecretaryName = meeting.Secretary?.FullName,
                    ProjectId = meeting.ProjectId,
                    ProjectName = meeting.ProjectName,
                    IsPrivate = meeting.IsPrivate,
                    GuestsCanInviteOthers = meeting.GuestsCanInviteOthers,
                    OrganizerId = meeting.Organizer.Id,
                    OrganizerName = meeting.Organizer.FullName,
                    Participants = meeting.Participants.Select(p => new MeetingParticipantFormItem { UserId = p.UserId, FullName = p.FullName, IsRequired = p.IsRequired }).ToList()
                };
                await FillRoomOptionsAsync(model);
                return View(model);
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return NotFound();
            }
        }

        // Lưu chỉnh sửa. Cuộc họp thuộc chuỗi lặp thì gửi kèm phạm vi (chỉ buổi này hay cả các buổi sau); ETag đi trong header If-Match
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, MeetingFormViewModel model)
        {
            model.Id = id;
            ValidateTimes(model);
            if (model.ChairId == null)
            {
                ModelState.AddModelError(nameof(model.ChairId), "Vui lòng chọn chủ trì");
            }
            if (ModelState.IsValid)
            {
                try
                {
                    await _apiClient.PutAsync<MeetingDTO>($"meetings/{id}?scope={(model.SeriesId != null ? model.Scope : SeriesScope.This)}", ToUpdateRequest(model), model.ETag ?? string.Empty);
                    TempData[AccountController.SuccessMessageKey] = model.SeriesId != null && model.Scope == SeriesScope.Following ? "Đã cập nhật buổi họp này và các buổi sau" : "Đã cập nhật cuộc họp";
                    return RedirectToAction(nameof(Details), new { id });
                }
                catch (ApiException exception) when (exception.Code == ErrorCodes.ConcurrencyConflict)
                {
                    TempData[AccountController.ErrorMessageKey] = "Cuộc họp vừa được người khác cập nhật, vui lòng kiểm tra lại rồi lưu";
                    return RedirectToAction(nameof(Edit), new { id });
                }
                catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
                {
                    return NotFound();
                }
                catch (ApiException exception) when (exception.Status == StatusCodes.Status403Forbidden)
                {
                    return StatusCode(StatusCodes.Status403Forbidden);
                }
                catch (ApiException exception) when (TryAddMeetingError(model, exception))
                {
                    // Lỗi đã nằm trong model / ModelState, hiển thị lại form
                }
            }

            await FillRoomOptionsAsync(model);
            return View(model);
        }

        // FR-MTG-05, SRS 9.3: kiểm tra trước khi lưu (trùng phòng, cảnh báo, phòng trống thay thế)
        [HttpPost("/ajax/meetings/check")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AjaxCheck(MeetingFormViewModel model)
        {
            ValidateTimes(model);
            if (!ModelState.IsValid)
            {
                var message = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault(m => !string.IsNullOrEmpty(m));
                return BadRequest(new { message = message ?? "Thông tin chưa hợp lệ" });
            }

            try
            {
                var result = await _apiClient.PostAsync<MeetingCheckResultDTO>("meetings/check", ToCreateRequest(model));
                return Json(new
                {
                    roomConflict = result.RoomConflict,
                    conflictDates = result.ConflictDates.Select(d => DateTime.ParseExact(d, "yyyy-MM-dd", null).ToString("dd/MM/yyyy")),
                    warnings = result.Warnings.Select(w => MeetingLabels.Warning(w)),
                    suggestedRooms = result.SuggestedRooms.Select(r => new { id = r.Id, name = r.Name, capacity = r.Capacity })
                });
            }
            catch (ApiException exception) when (exception.Status is StatusCodes.Status400BadRequest or StatusCodes.Status409Conflict)
            {
                return BadRequest(new { message = exception.Problem.Errors.SelectMany(e => e.Value).FirstOrDefault() ?? exception.Problem.Detail ?? exception.Problem.Title });
            }
        }

        // ---------- SCR-09: các thao tác ở trang chi tiết ----------

        // FR-MTG-18: gửi lời mời từ Nháp; cảnh báo mềm (BR-MTG-04) hỏi lại trước khi gửi
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Publish(int id, string? eTag, bool ignoreWarnings = false)
        {
            try
            {
                await _apiClient.PostAsync<MeetingDTO>($"meetings/{id}/publish", new PublishMeetingRequestDTO { IgnoreWarnings = ignoreWarnings }, eTag ?? string.Empty);
                TempData[AccountController.SuccessMessageKey] = "Đã gửi lời mời họp";
            }
            catch (ApiException exception) when (exception.Code == ErrorCodes.MeetingWarnings)
            {
                return View("Warnings", new MeetingWarningsViewModel
                {
                    Action = nameof(Publish),
                    MeetingId = id,
                    Heading = "Gửi lời mời họp",
                    ConfirmLabel = "Vẫn gửi lời mời",
                    BackUrl = Url.Action(nameof(Details), new { id })!,
                    Warnings = ReadWarnings(exception),
                    Fields = new() { new("id", id.ToString()), new("eTag", eTag ?? string.Empty), new("ignoreWarnings", "true") }
                });
            }
            catch (ApiException exception) when (IsBusinessError(exception))
            {
                TempData[AccountController.ErrorMessageKey] = DescribeError(exception);
            }
            return RedirectToAction(nameof(Details), new { id });
        }

        // Bắt đầu họp (API chặn nếu còn sớm hơn 15 phút so với giờ họp)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Start(int id, string? eTag) =>
            RunAsync(id, () => _apiClient.PostAsync<MeetingDTO>($"meetings/{id}/start", null, eTag ?? string.Empty), "Đã bắt đầu cuộc họp");

        // Kết thúc cuộc họp
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Close(int id, string? eTag) =>
            RunAsync(id, () => _apiClient.PostAsync<MeetingDTO>($"meetings/{id}/close", null, eTag ?? string.Empty), "Đã kết thúc cuộc họp");

        // Mở lại cuộc họp đã kết thúc
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Reopen(int id, string? eTag) =>
            RunAsync(id, () => _apiClient.PostAsync<MeetingDTO>($"meetings/{id}/reopen", null, eTag ?? string.Empty), "Đã mở lại cuộc họp");

        // Hủy cuộc họp kèm lý do; với chuỗi lặp có thể hủy chỉ buổi này hoặc cả các buổi sau
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Cancel(int id, string? eTag, string? reason, SeriesScope scope = SeriesScope.This) =>
            RunAsync(id, () => _apiClient.PostAsync<MeetingDTO>($"meetings/{id}/cancel", new CancelMeetingRequestDTO { Reason = reason ?? string.Empty, Scope = scope }, eTag ?? string.Empty),
                scope == SeriesScope.Following ? "Đã hủy buổi họp này và các buổi sau" : "Đã hủy cuộc họp");

        // Xóa cuộc họp nháp; ETag đi kèm để API biết nháp chưa bị ai sửa
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteDraft(int id, string? eTag)
        {
            try
            {
                await _apiClient.DeleteAsync($"meetings/{id}", eTag ?? string.Empty);
                TempData[AccountController.SuccessMessageKey] = "Đã xóa cuộc họp nháp";
                return RedirectToAction(nameof(Index));
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return NotFound();
            }
            catch (ApiException exception) when (IsBusinessError(exception))
            {
                TempData[AccountController.ErrorMessageKey] = DescribeError(exception);
                return RedirectToAction(nameof(Details), new { id });
            }
        }

        // FR-MTG-02, 09, 22: mời thêm người hoặc cả phòng ban
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddParticipants(int id, List<int> userIds, List<int> departmentIds, bool isRequired, bool ignoreWarnings = false)
        {
            if (userIds.Count == 0 && departmentIds.Count == 0)
            {
                TempData[AccountController.ErrorMessageKey] = "Vui lòng chọn người hoặc phòng ban cần mời";
                return RedirectToAction(nameof(Details), new { id });
            }

            try
            {
                await _apiClient.PostAsync<List<MeetingParticipantDTO>>($"meetings/{id}/participants",
                    new AddMeetingParticipantsRequestDTO { UserIds = userIds, DepartmentIds = departmentIds, IsRequired = isRequired, IgnoreWarnings = ignoreWarnings });
                TempData[AccountController.SuccessMessageKey] = "Đã cập nhật danh sách người tham dự";
            }
            catch (ApiException exception) when (exception.Code == ErrorCodes.MeetingWarnings)
            {
                var fields = new List<KeyValuePair<string, string>> { new("id", id.ToString()), new("isRequired", isRequired ? "true" : "false"), new("ignoreWarnings", "true") };
                fields.AddRange(userIds.Select(u => new KeyValuePair<string, string>("userIds", u.ToString())));
                fields.AddRange(departmentIds.Select(d => new KeyValuePair<string, string>("departmentIds", d.ToString())));
                return View("Warnings", new MeetingWarningsViewModel
                {
                    Action = nameof(AddParticipants),
                    MeetingId = id,
                    Heading = "Thêm người tham dự",
                    ConfirmLabel = "Vẫn thêm",
                    BackUrl = Url.Action(nameof(Details), new { id })!,
                    Warnings = ReadWarnings(exception),
                    Fields = fields
                });
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return NotFound();
            }
            catch (ApiException exception) when (IsBusinessError(exception))
            {
                TempData[AccountController.ErrorMessageKey] = DescribeError(exception);
            }
            return RedirectToAction(nameof(Details), new { id });
        }

        // Bỏ một người khỏi danh sách tham dự
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> RemoveParticipant(int id, int userId) =>
            RunAsync(id, () => _apiClient.DeleteAsync($"meetings/{id}/participants/{userId}"), "Đã xóa người khỏi cuộc họp");

        // FR-MTG-13: điểm danh khi Đang họp
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveAttendance(int id, List<AttendanceItemDTO> items)
        {
            if (Request.Headers["X-Requested-With"] != "XMLHttpRequest")
            {
                return await RunAsync(id, () => _apiClient.PutAsync<List<MeetingParticipantDTO>>($"meetings/{id}/attendance", new UpdateAttendanceRequestDTO { Items = items }), "Đã lưu điểm danh");
            }
            try
            {
                await _apiClient.PutAsync<List<MeetingParticipantDTO>>($"meetings/{id}/attendance", new UpdateAttendanceRequestDTO { Items = items });
                return Json(new { message = "Đã lưu điểm danh" });
            }
            catch (ApiException exception)
            {
                return StatusCode(exception.Status, new { message = exception.Problem.Detail ?? exception.Problem.Title ?? "Không lưu được điểm danh. Vui lòng thử lại." });
            }
        }

        // FR-MTG-20: agenda
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> AddAgendaItem(int id, string? title, int? presenterId) =>
            RunAsync(id, () => _apiClient.PostAsync<MeetingAgendaItemDTO>($"meetings/{id}/agenda-items",
                new MeetingAgendaItemInputDTO { Title = title ?? string.Empty, PresenterId = presenterId }), "Đã thêm mục vào chương trình họp");

        // Sửa tiêu đề và người trình bày của một mục chương trình họp
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> UpdateAgendaItem(int id, int itemId, string? title, int? presenterId) =>
            RunAsync(id, () => _apiClient.PutAsync<MeetingAgendaItemDTO>($"meetings/{id}/agenda-items/{itemId}",
                new UpdateAgendaItemRequestDTO { Title = title ?? string.Empty, PresenterId = presenterId }), "Đã cập nhật mục chương trình họp");

        // Đánh dấu "Đã thảo luận" cần giữ nguyên tiêu đề và người trình bày nên đọc lại mục trước khi gửi
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> ToggleAgendaItem(int id, int itemId, bool isDiscussed) =>
            RunAsync(id, async () =>
            {
                var item = await FindAgendaItemAsync(id, itemId);
                await _apiClient.PutAsync<MeetingAgendaItemDTO>($"meetings/{id}/agenda-items/{itemId}",
                    new UpdateAgendaItemRequestDTO { Title = item.Title, PresenterId = item.PresenterId, IsDiscussed = isDiscussed });
            }, "Đã cập nhật chương trình họp");

        // Đổi vị trí: lên / xuống một nấc bằng cách đặt thứ tự vào giữa hai mục lân cận (SortOrder là số thực)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> MoveAgendaItem(int id, int itemId, string direction) =>
            RunAsync(id, async () =>
            {
                var items = (await _apiClient.GetAsync<List<MeetingAgendaItemDTO>>($"meetings/{id}/agenda-items")).OrderBy(i => i.SortOrder).ToList();
                var index = items.FindIndex(i => i.Id == itemId);
                var item = items[index];
                double sortOrder;
                if (direction == "up" && index > 0)
                {
                    sortOrder = index == 1 ? items[0].SortOrder - 1 : (items[index - 2].SortOrder + items[index - 1].SortOrder) / 2;
                }
                else if (direction == "down" && index < items.Count - 1)
                {
                    sortOrder = index == items.Count - 2 ? items[index + 1].SortOrder + 1 : (items[index + 1].SortOrder + items[index + 2].SortOrder) / 2;
                }
                else
                {
                    return;
                }
                await _apiClient.PutAsync<MeetingAgendaItemDTO>($"meetings/{id}/agenda-items/{itemId}",
                    new UpdateAgendaItemRequestDTO { Title = item.Title, PresenterId = item.PresenterId, SortOrder = sortOrder });
            }, "Đã đổi thứ tự mục chương trình họp");

        // Xóa một mục chương trình họp
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> DeleteAgendaItem(int id, int itemId) =>
            RunAsync(id, () => _apiClient.DeleteAsync($"meetings/{id}/agenda-items/{itemId}"), "Đã xóa mục chương trình họp");

        // FR-MIN-02: tạo công việc mới ngay trong cuộc họp (chủ trì, thư ký, khi Đang họp)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> CreateMeetingTask(int id, string? title, int? assigneeId, DateOnly? dueDate, TaskPriority? priority, string? description) =>
            RunAsync(id, () => _apiClient.PostAsync<MeetingTaskDTO>($"meetings/{id}/tasks", new CreateMeetingTaskRequestDTO
            {
                Title = title ?? string.Empty,
                Description = description,
                AssigneeId = assigneeId,
                DueDate = dueDate,
                Priority = priority ?? TaskPriority.Medium
            }), "Đã tạo việc cần làm sau họp");

        // FR-MIN-08: liên kết công việc có sẵn
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> LinkTask(int id, int? taskId)
        {
            if (taskId == null)
            {
                TempData[AccountController.ErrorMessageKey] = "Vui lòng chọn công việc cần liên kết";
                return Task.FromResult<IActionResult>(RedirectToAction(nameof(Details), new { id }));
            }

            return RunAsync(id, () => _apiClient.PostAsync<MeetingTaskDTO>($"meetings/{id}/linked-tasks", new LinkTaskRequestDTO { TaskId = taskId }),
                "Đã liên kết công việc vào cuộc họp");
        }

        // Gỡ liên kết giữa công việc và cuộc họp, công việc vẫn còn
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> UnlinkTask(int id, int taskId) =>
            RunAsync(id, () => _apiClient.DeleteAsync($"meetings/{id}/linked-tasks/{taskId}"), "Đã bỏ liên kết công việc");

        // FR-MTG-16: tải file .ics (chuỗi lặp xuất kèm quy tắc lặp)
        [HttpGet]
        public async Task<IActionResult> Ics(int id)
        {
            try
            {
                var (content, contentType, fileName) = await _apiClient.DownloadFileAsync($"meetings/{id}/ics");
                Response.Headers["X-Content-Type-Options"] = "nosniff";
                return File(content, contentType, fileName);
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return NotFound();
            }
        }

        // FR-MTG-17, SRS 9.3: rảnh/bận của những người đã chọn trong một ngày (giờ Việt Nam), không kèm tiêu đề
        [HttpGet("/ajax/availability")]
        public async Task<IActionResult> AjaxAvailability(string? userIds, DateTime? date)
        {
            if (date == null || string.IsNullOrWhiteSpace(userIds))
            {
                return BadRequest(new { message = "Vui lòng chọn ngày và ít nhất một người" });
            }

            var fromUtc = DateTime.SpecifyKind(date.Value.Date.AddHours(-VietnamOffsetHours), DateTimeKind.Utc);
            var url = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString("availability", new Dictionary<string, string?>
            {
                ["userIds"] = userIds,
                ["from"] = fromUtc.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                ["to"] = fromUtc.AddDays(1).ToString("yyyy-MM-ddTHH:mm:ssZ")
            });
            try
            {
                var result = await _apiClient.GetAsync<List<MeetingAndTaskManagement_Contracts.DTO.Availability.UserAvailabilityDTO>>(url);
                return Json(result.Select(u => new
                {
                    userId = u.UserId,
                    slots = u.Slots.Select(s => new
                    {
                        start = VietnamTime.FromUtc(s.Start).ToString("HH:mm"),
                        end = VietnamTime.FromUtc(s.End).ToString("HH:mm"),
                        tentative = s.Status == AvailabilityStatus.Tentative
                    })
                }));
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status400BadRequest)
            {
                return BadRequest(new { message = exception.Problem.Errors.SelectMany(e => e.Value).FirstOrDefault() ?? exception.Problem.Detail ?? exception.Problem.Title });
            }
        }

        // ---------- hỗ trợ ----------

        private const int VietnamOffsetHours = 7;

        // Thao tác ghi ở trang chi tiết: thành công báo toast; lỗi nghiệp vụ báo trên trang chi tiết thay vì trang lỗi
        private async Task<IActionResult> RunAsync(int id, Func<Task> action, string success)
        {
            try
            {
                await action();
                TempData[AccountController.SuccessMessageKey] = success;
            }
            catch (ApiException exception) when (IsBusinessError(exception))
            {
                TempData[AccountController.ErrorMessageKey] = DescribeError(exception);
            }
            return RedirectToAction(nameof(Details), new { id });
        }

        // Các mã HTTP (400, 403, 404, 409, 412) API dùng khi vi phạm quy tắc nghiệp vụ, hiện thành thông báo trên trang. Lỗi khác (500...) để bộ lọc lỗi chung xử lý
        private static bool IsBusinessError(ApiException exception) =>
            exception.Status is StatusCodes.Status400BadRequest or StatusCodes.Status403Forbidden or StatusCodes.Status404NotFound
                or StatusCodes.Status409Conflict or StatusCodes.Status412PreconditionFailed;

        // Đổi lỗi từ API thành câu tiếng Việt cho người dùng: ưu tiên mã lỗi đã biết, không có thì lấy lỗi đầu tiên của form hoặc Detail
        private static string DescribeError(ApiException exception)
        {
            if (exception.Code == ErrorCodes.ConcurrencyConflict)
            {
                return "Cuộc họp vừa được người khác cập nhật, vui lòng tải lại trang rồi thao tác lại";
            }
            if (exception.Code == ErrorCodes.MeetingTooEarly)
            {
                return "Cuộc họp hiện chưa tới giờ. Bạn chỉ có thể bắt đầu họp sớm nhất 15 phút trước giờ họp.";
            }
            if (exception.Code == ErrorCodes.RoomConflict)
            {
                return "Phòng đã có cuộc họp khác trong khoảng thời gian này";
            }
            if (exception.Code == ErrorCodes.ParticipantBusy)
            {
                return "Không thực hiện được vì có người đang bận ở cuộc họp khác: " + MeetingLabels.BusyPeople(ReadWarnings(exception));
            }
            var firstError = exception.Problem.Errors.SelectMany(e => e.Value).FirstOrDefault();
            return firstError ?? exception.Problem.Detail ?? exception.Problem.Title;
        }

        // Tìm một mục chương trình trong danh sách của cuộc họp; không có thì ném 404
        private async Task<MeetingAgendaItemDTO> FindAgendaItemAsync(int meetingId, int itemId)
        {
            var items = await _apiClient.GetAsync<List<MeetingAgendaItemDTO>>($"meetings/{meetingId}/agenda-items");
            return items.FirstOrDefault(i => i.Id == itemId)
                ?? throw new ApiException(new ApiProblem { Status = StatusCodes.Status404NotFound, Code = ErrorCodes.NotFound, Title = "Không tìm thấy mục chương trình họp" });
        }

        // Giờ kết thúc phải sau giờ bắt đầu, lỗi gắn vào ô giờ kết thúc
        private void ValidateTimes(MeetingFormViewModel model)
        {
            if (model.StartLocal != null && model.EndLocal != null && model.EndLocal <= model.StartLocal)
            {
                ModelState.AddModelError(nameof(model.EndLocal), "Thời gian kết thúc phải sau thời gian bắt đầu");
            }
        }

        // Làm tròn lên mốc :00 hoặc :30 kế tiếp, dùng làm giờ bắt đầu mặc định của form
        private static DateTime NextHalfHour(DateTime local)
        {
            var minutes = local.Minute < 30 ? 30 : 60;
            return new DateTime(local.Year, local.Month, local.Day, local.Hour, 0, 0).AddMinutes(minutes);
        }

        // Giờ nhập theo Việt Nam -> UTC (BR-GEN-01); giây luôn bằng 0 (BR-MTG-01)
        private static DateTimeOffset ToUtc(DateTime local) =>
            new(DateTime.SpecifyKind(new DateTime(local.Year, local.Month, local.Day, local.Hour, local.Minute, 0).AddHours(-VietnamOffsetHours), DateTimeKind.Utc));

        // BR-MTG-03: phòng chỉ dùng cho họp trực tiếp / kết hợp, link chỉ dùng cho họp trực tuyến / kết hợp
        private static int? RoomFor(MeetingFormViewModel model) => model.Type == MeetingType.Online ? null : model.RoomId;

        // Họp trực tiếp thì bỏ liên kết trực tuyến (BR-MTG-03)
        private static string? LinkFor(MeetingFormViewModel model) => model.Type == MeetingType.Offline ? null : model.OnlineLink;

        private static CreateMeetingRequestDTO ToCreateRequest(MeetingFormViewModel model) => new()
        {
            Title = model.Title,
            Description = model.Description,
            StartTime = model.StartLocal == null ? null : ToUtc(model.StartLocal.Value),
            EndTime = model.EndLocal == null ? null : ToUtc(model.EndLocal.Value),
            Type = model.Type,
            RoomId = RoomFor(model),
            OnlineLink = LinkFor(model),
            ChairId = model.ChairId,
            SecretaryId = model.SecretaryId,
            ProjectId = model.ProjectId,
            IsPrivate = model.IsPrivate,
            GuestsCanInviteOthers = model.GuestsCanInviteOthers,
            Participants = model.Participants.Select(p => new MeetingParticipantInputDTO { UserId = p.UserId, IsRequired = p.IsRequired }).ToList(),
            DepartmentIds = model.DepartmentIds,
            AgendaItems = model.AgendaTitles.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => new MeetingAgendaItemInputDTO { Title = t }).ToList(),
            SaveAsDraft = model.SubmitAction == "draft",
            Recurrence = string.IsNullOrWhiteSpace(model.RecurrenceRule) ? null : new MeetingRecurrenceInputDTO { Rule = model.RecurrenceRule },
            IgnoreWarnings = model.IgnoreWarnings
        };

        private static UpdateMeetingRequestDTO ToUpdateRequest(MeetingFormViewModel model) => new()
        {
            Title = model.Title,
            Description = model.Description,
            StartTime = model.StartLocal == null ? null : ToUtc(model.StartLocal.Value),
            EndTime = model.EndLocal == null ? null : ToUtc(model.EndLocal.Value),
            Type = model.Type,
            RoomId = RoomFor(model),
            OnlineLink = LinkFor(model),
            ChairId = model.ChairId,
            SecretaryId = model.SecretaryId,
            ProjectId = model.ProjectId,
            IsPrivate = model.IsPrivate,
            GuestsCanInviteOthers = model.GuestsCanInviteOthers,
            IgnoreWarnings = model.IgnoreWarnings
        };

        // Lỗi API của form: cảnh báo mềm (SRS 9.1: hộp thoại "Vẫn gửi" / "Sửa lại"), trùng phòng (kèm phòng gợi ý), hoặc lỗi nhập liệu
        private bool TryAddMeetingError(MeetingFormViewModel model, ApiException exception)
        {
            model.IgnoreWarnings = false;
            if (exception.Code == ErrorCodes.ParticipantBusy)
            {
                model.BusyPeople = ReadWarnings(exception);
                return true;
            }
            if (exception.Code == ErrorCodes.MeetingWarnings)
            {
                model.Warnings = ReadWarnings(exception);
                return true;
            }
            if (exception.Code == ErrorCodes.RoomConflict)
            {
                model.RoomConflict = true;
                model.SuggestedRooms = ReadExtension<List<SuggestedRoomDTO>>(exception, "suggestedRooms") ?? new();
                model.ConflictDates = ReadExtension<List<string>>(exception, "conflictDates") ?? new();
                ModelState.AddModelError(nameof(model.RoomId), "Phòng đã có cuộc họp khác trong khoảng thời gian này");
                return true;
            }
            return ModelState.TryAddApiProblem(exception, FormFieldByCode);
        }

        private static readonly Dictionary<string, string> FormFieldByCode = new()
        {
            [ErrorCodes.RoomInactive] = nameof(MeetingFormViewModel.RoomId),
            [ErrorCodes.ProjectArchived] = nameof(MeetingFormViewModel.ProjectId),
            [ErrorCodes.UserInactive] = nameof(MeetingFormViewModel.ChairId),
            [ErrorCodes.TooManyParticipants] = nameof(MeetingFormViewModel.Participants)
        };

        // Lấy danh sách cảnh báo (ví dụ người tham dự bận) API đính kèm trong lỗi, chưa chặn hẳn
        private static List<MeetingWarningDTO> ReadWarnings(ApiException exception) =>
            ReadExtension<List<MeetingWarningDTO>>(exception, "warnings") ?? new();

        private static T? ReadExtension<T>(ApiException exception, string key)
        {
            return exception.Problem.Extensions.TryGetValue(key, out var element)
                ? System.Text.Json.JsonSerializer.Deserialize<T>(element.GetRawText(), new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))
                : default;
        }

        // Nạp các danh sách chọn của form: phòng đang hoạt động và dự án (và phòng ban nếu đã chọn)
        private async Task FillRoomOptionsAsync(MeetingFormViewModel model)
        {
            var rooms = await _apiClient.GetAsync<PagedResultDTO<RoomDTO>>("rooms?isActive=true&pageSize=100&sortBy=name");
            model.RoomOptions = rooms.Items.Select(r => new RoomOption(r.Id, r.Name, r.Capacity)).ToList();

            // Dự án tôi tham gia (API chỉ trả dự án người dùng xem được); dự án đã gắn từ trước nhưng bị lưu trữ vẫn hiện để không mất liên kết khi sửa
            var projects = await _apiClient.GetAsync<PagedResultDTO<MeetingAndTaskManagement_Contracts.DTO.Projects.ProjectListItemDTO>>("projects?pageSize=100&sortBy=name");
            model.ProjectOptions = projects.Items.Select(p => new ProjectOption(p.Id, p.Name)).ToList();
            if (model.ProjectId is int currentProject && model.ProjectOptions.All(p => p.Id != currentProject))
            {
                model.ProjectOptions.Add(new ProjectOption(currentProject, model.ProjectName ?? $"Dự án #{currentProject}"));
            }

            if (model.DepartmentIds.Count > 0)
            {
                var tree = await _apiClient.GetAsync<List<DepartmentTreeNodeDTO>>("departments");
                void Collect(IEnumerable<DepartmentTreeNodeDTO> nodes)
                {
                    foreach (var node in nodes)
                    {
                        model.DepartmentNames[node.Id] = node.Name;
                        Collect(node.Children);
                    }
                }
                Collect(tree);
            }
        }

        // FR-MIN-05, FR-MIN-08: biên bản và việc cần làm sau họp; lỗi khi đọc chỉ ẩn phần đó, không làm hỏng trang chi tiết
        private async Task<MinutesDTO?> LoadMinutesAsync(int meetingId)
        {
            try
            {
                return await _apiClient.GetAsync<MinutesDTO>($"meetings/{meetingId}/minutes");
            }
            catch (ApiException exception) when (exception.Status >= StatusCodes.Status400BadRequest)
            {
                return null;
            }
        }

        // Nạp việc liên kết với cuộc họp; lỗi thì trả null để trang chi tiết vẫn mở, chỉ ẩn phần này
        private async Task<List<MeetingTaskDTO>?> LoadMeetingTasksAsync(int meetingId)
        {
            try
            {
                return await _apiClient.GetAsync<List<MeetingTaskDTO>>($"meetings/{meetingId}/tasks");
            }
            catch (ApiException exception) when (exception.Status >= StatusCodes.Status400BadRequest)
            {
                return null;
            }
        }

        // FR-MIN-07: lỗi khi đọc danh sách tài liệu không làm hỏng trang chi tiết, chỉ ẩn phần tài liệu
        private async Task<AttachmentListViewModel?> LoadAttachmentsAsync(int meetingId)
        {
            try
            {
                var list = await _apiClient.GetAsync<AttachmentListDTO>($"attachments?entityType={AttachmentEntityType.Meeting}&entityId={meetingId}");
                return new AttachmentListViewModel
                {
                    EntityType = AttachmentEntityType.Meeting,
                    EntityId = meetingId,
                    List = list,
                    ReturnUrl = Url.Action(nameof(Details), new { id = meetingId })!
                };
            }
            catch (ApiException exception) when (exception.Status >= StatusCodes.Status400BadRequest)
            {
                return null;
            }
        }

        // FR-MTG-06: người được mời phản hồi Tham gia / Từ chối / Chưa chắc
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Respond(int id, ParticipantResponse? response, string? comment, bool fromList = false, string? returnUrl = null)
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

            if (fromList && Url.IsLocalUrl(returnUrl)) { return LocalRedirect(returnUrl!); }
            return fromList ? RedirectToAction(nameof(Index))
                : RedirectToAction(nameof(Details), new { id });
        }
    }
}
