using System.Globalization;
using MeetingAndTaskManagement_Contracts.DTO.Calendar;
using MeetingAndTaskManagement_Contracts.DTO.Meetings;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using MeetingAndTaskManagement_Web.ApiClients;
using MeetingAndTaskManagement_Web.Models.Calendar;
using MeetingAndTaskManagement_Web.Models.Meetings;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_Web.Controllers
{
    // SCR-06: lịch cá nhân (FR-CAL-01 → 04). Lịch chạy ở chế độ UTC nhưng dữ liệu đã đổi sang giờ Việt Nam,
    // nên mọi giờ trao đổi với trình duyệt là giờ Việt Nam dạng không kèm múi giờ (BR-GEN-01)
    public class CalendarController : Controller
    {
        private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
        private const string LocalFormat = "yyyy-MM-ddTHH:mm:ss";

        private readonly ApiClient _apiClient;

        public CalendarController(ApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        public IActionResult Index() => View();

        // SRS 9.3: FullCalendar gọi với start / end của khung đang xem
        [HttpGet("/ajax/calendar/events")]
        public async Task<IActionResult> Events(string? start, string? end)
        {
            if (!TryParseLocal(start, out var from) || !TryParseLocal(end, out var to))
            {
                return BadRequest(new { message = "Khoảng thời gian không hợp lệ" });
            }

            try
            {
                var url = $"calendar?from={Uri.EscapeDataString(ToUtcString(from))}&to={Uri.EscapeDataString(ToUtcString(to))}";
                var events = await _apiClient.GetAsync<List<CalendarEventDTO>>(url);
                return Json(events.Select(CalendarEventMapper.ToFullCalendar));
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status400BadRequest)
            {
                return BadRequest(new { message = exception.Problem.Detail ?? exception.Problem.Title });
            }
        }

        // FR-CAL-03: kéo thả để dời giờ. Áp dụng đúng FR-MTG-07; lỗi hoặc cảnh báo thì lịch đưa sự kiện về chỗ cũ kèm thông báo
        [HttpPost("/ajax/meetings/{id:int}/move")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Move(int id, [FromBody] MoveMeetingAjaxRequest request)
        {
            if (!TryParseLocal(request.Start, out var start) || !TryParseLocal(request.End, out var end))
            {
                return BadRequest(new { message = "Thời gian không hợp lệ" });
            }

            try
            {
                var current = await _apiClient.GetWithETagAsync<MeetingDTO>($"meetings/{id}");
                var meeting = current.Value;
                if (!meeting.AllowedActions.Contains(MeetingActions.Edit))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new { message = "Bạn không thể dời lịch cuộc họp này" });
                }

                await _apiClient.PutAsync<MeetingDTO>($"meetings/{id}", new UpdateMeetingRequestDTO
                {
                    Title = meeting.Title,
                    Description = meeting.Description,
                    StartTime = new DateTimeOffset(DateTime.SpecifyKind(start - VietnamOffset, DateTimeKind.Utc)),
                    EndTime = new DateTimeOffset(DateTime.SpecifyKind(end - VietnamOffset, DateTimeKind.Utc)),
                    Type = meeting.Type,
                    RoomId = meeting.RoomId,
                    OnlineLink = meeting.OnlineLink,
                    ChairId = meeting.Chair.Id,
                    SecretaryId = meeting.Secretary?.Id,
                    ProjectId = meeting.ProjectId,
                    IsPrivate = meeting.IsPrivate,
                    GuestsCanInviteOthers = meeting.GuestsCanInviteOthers
                }, current.ETag ?? string.Empty);
                return Json(new { ok = true });
            }
            catch (ApiException exception) when (exception.Code == ErrorCodes.MeetingWarnings)
            {
                var warnings = exception.Problem.Extensions.TryGetValue("warnings", out var element)
                    ? System.Text.Json.JsonSerializer.Deserialize<List<MeetingWarningDTO>>(element.GetRawText(), new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)) ?? new()
                    : new List<MeetingWarningDTO>();
                var detail = string.Join("; ", warnings.Select(MeetingLabels.Warning));
                return Conflict(new { message = $"Không dời được lịch: {detail}. Mở cuộc họp để sửa và xác nhận nếu vẫn muốn dời." });
            }
            catch (ApiException exception) when (exception.Code == ErrorCodes.ParticipantBusy)
            {
                var busy = exception.Problem.Extensions.TryGetValue("warnings", out var busyElement)
                    ? System.Text.Json.JsonSerializer.Deserialize<List<MeetingWarningDTO>>(busyElement.GetRawText(), new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)) ?? new()
                    : new List<MeetingWarningDTO>();
                return Conflict(new { message = $"Không dời được lịch vì có người đang bận ở cuộc họp khác: {MeetingLabels.BusyPeople(busy)}." });
            }
            catch (ApiException exception) when (exception.Code == ErrorCodes.RoomConflict)
            {
                return Conflict(new { message = "Không dời được lịch: phòng đã có cuộc họp khác trong khoảng thời gian này." });
            }
            catch (ApiException exception) when (exception.Status is StatusCodes.Status400BadRequest or StatusCodes.Status403Forbidden
                or StatusCodes.Status404NotFound or StatusCodes.Status409Conflict or StatusCodes.Status412PreconditionFailed)
            {
                var message = exception.Code == ErrorCodes.ConcurrencyConflict
                    ? "Cuộc họp vừa được người khác cập nhật, vui lòng tải lại lịch."
                    : exception.Problem.Errors.SelectMany(e => e.Value).FirstOrDefault() ?? exception.Problem.Detail ?? exception.Problem.Title;
                return StatusCode(exception.Status == StatusCodes.Status412PreconditionFailed ? StatusCodes.Status409Conflict : exception.Status, new { message });
            }
        }

        private static bool TryParseLocal(string? value, out DateTime local)
        {
            // Chuỗi có thể kèm hậu tố Z do FullCalendar chạy ở chế độ UTC; phần giờ chính là giờ Việt Nam
            var ok = DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed);
            local = parsed;
            return ok;
        }

        private static string ToUtcString(DateTime local) =>
            DateTime.SpecifyKind(local - VietnamOffset, DateTimeKind.Utc).ToString("yyyy-MM-ddTHH:mm:ss'Z'", CultureInfo.InvariantCulture);
    }

    public class MoveMeetingAjaxRequest
    {
        public string? Start { get; set; }
        public string? End { get; set; }
    }
}
