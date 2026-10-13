using System.IdentityModel.Tokens.Jwt;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Meetings;
using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Meetings;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    [ApiController]
    [Route("api/v1/meetings")]
    [Authorize]
    public class MeetingsController : ControllerBase
    {
        private readonly IMeetingService _meetingService;

        public MeetingsController(IMeetingService meetingService)
        {
            _meetingService = meetingService;
        }

        // FR-MTG-01, 02, 18
        [HttpPost]
        public async Task<ActionResult<MeetingCreatedDTO>> Create(CreateMeetingRequestDTO request)
        {
            var result = await _meetingService.CreateAsync(GetUserId(), request, IsAdmin());
            Response.Headers.ETag = result.ETag;
            return CreatedAtAction(nameof(Get), new { id = result.Meeting.Id }, result.Meeting);
        }

        // BR-MTG-23: cuộc họp sắp tới giờ mà tôi có quyền bắt đầu (trước 15 phút đến 15 phút sau giờ họp), cho thẻ nhắc nổi
        [HttpGet("my-start")]
        public async Task<ActionResult<List<MeetingStartReminderDTO>>> GetMyStart()
        {
            return Ok(await _meetingService.GetMyStartRemindersAsync(GetUserId()));
        }

        // BR-MTG-22: lượt giữ phòng còn hạn của tôi (danh sách rỗng hoặc một phần tử), cho thẻ nhắc đếm ngược
        [HttpGet("my-hold")]
        public async Task<ActionResult<List<MeetingHoldDTO>>> GetMyHold()
        {
            return Ok(await _meetingService.GetMyHoldAsync(GetUserId()));
        }

        // BR-MTG-22: hoàn tất lượt giữ phòng thành cuộc họp đầy đủ (người đặt phòng, trong thời gian giữ)
        [HttpPost("{id:int}/complete")]
        public async Task<ActionResult<MeetingCreatedDTO>> CompleteBooking(int id, CreateMeetingRequestDTO request)
        {
            var result = await _meetingService.CompleteBookingAsync(id, GetUserId(), IsAdmin(), request);
            Response.Headers.ETag = result.ETag;
            return CreatedAtAction(nameof(Get), new { id = result.Meeting.Id }, result.Meeting);
        }

        // FR-MTG-05: kiểm tra trước (không lưu) trùng phòng, cảnh báo và phòng trống thay thế
        [HttpPost("check")]
        public async Task<ActionResult<MeetingCheckResultDTO>> Check(CreateMeetingRequestDTO request)
        {
            return Ok(await _meetingService.CheckAsync(GetUserId(), request, IsAdmin()));
        }

        // FR-MTG-10
        [HttpGet]
        public async Task<ActionResult<PagedResultDTO<MeetingListItemDTO>>> GetList([FromQuery] MeetingQueryDTO query)
        {
            return Ok(await _meetingService.GetListAsync(GetUserId(), User.IsInRole(nameof(Role.Admin)), query));
        }

        // FR-MTG-11
        [HttpGet("{id:int}")]
        public async Task<ActionResult<MeetingDTO>> Get(int id)
        {
            var result = await _meetingService.GetAsync(id, GetUserId(), User.IsInRole(nameof(Role.Admin)));
            Response.Headers.ETag = result.ETag;
            return Ok(result.Meeting);
        }

        // FR-MTG-07, 21: bắt buộc If-Match (SRS 8.1); thiếu thì 428, không khớp thì 412
        [HttpPut("{id:int}")]
        public async Task<ActionResult<MeetingDTO>> Update(int id, UpdateMeetingRequestDTO request, [FromQuery] SeriesScope scope = SeriesScope.This)
        {
            var result = await _meetingService.UpdateAsync(id, GetUserId(), User.IsInRole(nameof(Role.Admin)), GetExpectedRowVersion(), request, scope);
            Response.Headers.ETag = result.ETag;
            return Ok(result.Meeting);
        }

        // FR-MTG-13: điểm danh (chủ trì, thư ký, khi Đang họp); dữ liệu con nên không cần If-Match
        [HttpPut("{id:int}/attendance")]
        public async Task<ActionResult<List<MeetingParticipantDTO>>> UpdateAttendance(int id, UpdateAttendanceRequestDTO request)
        {
            return Ok(await _meetingService.UpdateAttendanceAsync(id, GetUserId(), IsAdmin(), request));
        }

        // FR-MTG-20: danh sách mục agenda theo thứ tự
        [HttpGet("{id:int}/agenda-items")]
        public async Task<ActionResult<List<MeetingAgendaItemDTO>>> GetAgendaItems(int id)
        {
            return Ok(await _meetingService.GetAgendaItemsAsync(id, GetUserId(), IsAdmin()));
        }

        // FR-MTG-20: thêm mục agenda vào cuối danh sách; dữ liệu con nên không cần If-Match
        [HttpPost("{id:int}/agenda-items")]
        public async Task<ActionResult<MeetingAgendaItemDTO>> AddAgendaItem(int id, MeetingAgendaItemInputDTO request)
        {
            var item = await _meetingService.AddAgendaItemAsync(id, GetUserId(), IsAdmin(), request);
            return CreatedAtAction(nameof(GetAgendaItems), new { id }, item);
        }

        // FR-MTG-20: sửa mục (kể cả sortOrder, isDiscussed)
        [HttpPut("{id:int}/agenda-items/{itemId:int}")]
        public async Task<ActionResult<MeetingAgendaItemDTO>> UpdateAgendaItem(int id, int itemId, UpdateAgendaItemRequestDTO request)
        {
            return Ok(await _meetingService.UpdateAgendaItemAsync(id, itemId, GetUserId(), IsAdmin(), request));
        }

        // FR-MTG-20: xóa mục agenda
        [HttpDelete("{id:int}/agenda-items/{itemId:int}")]
        public async Task<IActionResult> DeleteAgendaItem(int id, int itemId)
        {
            await _meetingService.DeleteAgendaItemAsync(id, itemId, GetUserId(), IsAdmin());
            return NoContent();
        }

        // FR-MTG-02, 09, 22: thêm người tham dự; dữ liệu con nên không cần If-Match
        [HttpPost("{id:int}/participants")]
        public async Task<ActionResult<List<MeetingParticipantDTO>>> AddParticipants(int id, AddMeetingParticipantsRequestDTO request)
        {
            return Ok(await _meetingService.AddParticipantsAsync(id, GetUserId(), IsAdmin(), request));
        }

        // FR-MTG-09: xóa người tham dự
        [HttpDelete("{id:int}/participants/{userId:int}")]
        public async Task<IActionResult> RemoveParticipant(int id, int userId)
        {
            await _meetingService.RemoveParticipantAsync(id, GetUserId(), IsAdmin(), userId);
            return NoContent();
        }

        // FR-MTG-06: phản hồi lời mời; dữ liệu con nên không cần If-Match
        [HttpPut("{id:int}/response")]
        public async Task<IActionResult> Respond(int id, RespondToMeetingRequestDTO request)
        {
            await _meetingService.RespondAsync(id, GetUserId(), IsAdmin(), request);
            return NoContent();
        }

        // FR-MTG-19: bắt đầu (Scheduled → InProgress); bắt buộc If-Match
        [HttpPost("{id:int}/start")]
        public async Task<ActionResult<MeetingDTO>> Start(int id)
        {
            return await RespondAsync(_meetingService.StartAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion()));
        }

        // FR-MTG-19: kết thúc (InProgress → Closed), khóa agenda, biên bản, điểm danh; bắt buộc If-Match
        [HttpPost("{id:int}/close")]
        public async Task<ActionResult<MeetingDTO>> Close(int id)
        {
            return await RespondAsync(_meetingService.CloseAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion()));
        }

        // FR-MTG-19: mở lại (Closed → InProgress); bắt buộc If-Match
        [HttpPost("{id:int}/reopen")]
        public async Task<ActionResult<MeetingDTO>> Reopen(int id)
        {
            return await RespondAsync(_meetingService.ReopenAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion()));
        }

        // FR-MTG-08: hủy (Scheduled → Cancelled), bắt buộc lý do; bắt buộc If-Match
        [HttpPost("{id:int}/cancel")]
        public async Task<ActionResult<MeetingDTO>> Cancel(int id, CancelMeetingRequestDTO request)
        {
            return await RespondAsync(_meetingService.CancelAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion(), request));
        }

        // FR-MTG-18: gửi lời mời từ Nháp (Draft → Scheduled); bắt buộc If-Match
        [HttpPost("{id:int}/publish")]
        public async Task<ActionResult<MeetingDTO>> Publish(int id, [FromBody] PublishMeetingRequestDTO? request = null)
        {
            var result = await _meetingService.PublishAsync(id, GetUserId(), User.IsInRole(nameof(Role.Admin)), GetExpectedRowVersion(), request?.IgnoreWarnings ?? false);
            Response.Headers.ETag = result.ETag;
            return Ok(result.Meeting);
        }

        // FR-MTG-18: xóa hẳn cuộc họp Nháp; bắt buộc If-Match
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteDraft(int id)
        {
            await _meetingService.DeleteDraftAsync(id, GetUserId(), User.IsInRole(nameof(Role.Admin)), GetExpectedRowVersion());
            return NoContent();
        }

        // FR-MTG-16: tải file .ics (endpoint 54); ai xem được cuộc họp thì tải được
        [HttpGet("{id:int}/ics")]
        public async Task<IActionResult> ExportIcs(int id)
        {
            var content = await _meetingService.ExportIcsAsync(id, GetUserId(), IsAdmin());
            return File(System.Text.Encoding.UTF8.GetBytes(content), "text/calendar; charset=utf-8", $"meeting-{id}.ics");
        }

        private bool IsAdmin() => User.IsInRole(nameof(Role.Admin));

        // Trả 200 kèm chi tiết cuộc họp và ETag mới
        private async Task<ActionResult<MeetingDTO>> RespondAsync(Task<MeetingGetResult> action)
        {
            var result = await action;
            Response.Headers.ETag = result.ETag;
            return Ok(result.Meeting);
        }

        private byte[] GetExpectedRowVersion()
        {
            var header = Request.Headers.IfMatch.ToString();
            if (string.IsNullOrWhiteSpace(header))
            {
                throw new AppException(ErrorCodes.PreconditionRequired);
            }

            var value = header.Trim();
            if (value.StartsWith("W/", StringComparison.Ordinal))
            {
                value = value[2..];
            }
            value = value.Trim('"');

            var buffer = new byte[16];
            return Convert.TryFromBase64String(value, buffer, out var written) && written == 8
                ? buffer[..written]
                : throw new AppException(ErrorCodes.ValidationError, "Giá trị If-Match không hợp lệ");
        }

        private int GetUserId()
        {
            return int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
                ? userId
                : throw new AppException(ErrorCodes.Unauthorized);
        }
    }
}
