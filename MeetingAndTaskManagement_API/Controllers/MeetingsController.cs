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
    // Cuộc họp: tạo, sửa, mời, phản hồi, bắt đầu/kết thúc/hủy, agenda, điểm danh.
    // Các thao tác sửa trạng thái bắt buộc If-Match; thao tác trên dữ liệu con (người tham dự, agenda, phản hồi) thì không cần.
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

        // Tạo cuộc họp, lượt đặt phòng, lượt giữ phòng hoặc bản nháp tùy dữ liệu gửi lên. Trả 201 kèm ETag. (FR-MTG-01, 02, 18)
        [HttpPost]
        public async Task<ActionResult<MeetingCreatedDTO>> Create(CreateMeetingRequestDTO request)
        {
            var result = await _meetingService.CreateAsync(GetUserId(), request, IsAdmin());
            Response.Headers.ETag = result.ETag;
            return CreatedAtAction(nameof(Get), new { id = result.Meeting.Id }, result.Meeting);
        }

        // Cuộc họp sắp đến giờ mà tôi tham dự, cho thẻ nhắc nổi (người được bắt đầu họp sẽ thấy nút mở họp) (BR-MTG-23)
        [HttpGet("my-start")]
        public async Task<ActionResult<List<MeetingStartReminderDTO>>> GetMyStart()
        {
            return Ok(await _meetingService.GetMyStartRemindersAsync(GetUserId()));
        }

        // Lượt giữ phòng còn hạn của tôi, cho thẻ đếm ngược hoàn tất cuộc họp (BR-MTG-22)
        [HttpGet("my-hold")]
        public async Task<ActionResult<List<MeetingHoldDTO>>> GetMyHold()
        {
            return Ok(await _meetingService.GetMyHoldAsync(GetUserId()));
        }

        // Hoàn tất lượt giữ phòng thành cuộc họp thật. Phòng và giờ lấy từ lượt giữ, không nhận từ dữ liệu gửi lên (BR-MTG-22)
        [HttpPost("{id:int}/complete")]
        public async Task<ActionResult<MeetingCreatedDTO>> CompleteBooking(int id, CreateMeetingRequestDTO request)
        {
            var result = await _meetingService.CompleteBookingAsync(id, GetUserId(), IsAdmin(), request);
            Response.Headers.ETag = result.ETag;
            return CreatedAtAction(nameof(Get), new { id = result.Meeting.Id }, result.Meeting);
        }

        // Kiểm tra trước khi lưu: có trùng phòng không, có cảnh báo gì, phòng nào đang trống. Không ghi gì vào CSDL (FR-MTG-05)
        [HttpPost("check")]
        public async Task<ActionResult<MeetingCheckResultDTO>> Check(CreateMeetingRequestDTO request)
        {
            return Ok(await _meetingService.CheckAsync(GetUserId(), request, IsAdmin()));
        }

        // Danh sách cuộc họp theo tab (sắp tới, đã qua, tôi tổ chức, được mời...), có lọc và phân trang. (FR-MTG-10)
        [HttpGet]
        public async Task<ActionResult<PagedResultDTO<MeetingListItemDTO>>> GetList([FromQuery] MeetingQueryDTO query)
        {
            return Ok(await _meetingService.GetListAsync(GetUserId(), User.IsInRole(nameof(Role.Admin)), query));
        }

        // Chi tiết cuộc họp kèm ETag và danh sách hành động người xem được làm. (FR-MTG-11)
        [HttpGet("{id:int}")]
        public async Task<ActionResult<MeetingDTO>> Get(int id)
        {
            var result = await _meetingService.GetAsync(id, GetUserId(), User.IsInRole(nameof(Role.Admin)));
            Response.Headers.ETag = result.ETag;
            return Ok(result.Meeting);
        }

        // Sửa cuộc họp. Với chuỗi họp lặp, scope cho biết chỉ sửa buổi này hay cả các buổi sau (FR-MTG-07, 21)
        // Thiếu thì 428, không khớp thì 412.
        [HttpPut("{id:int}")]
        public async Task<ActionResult<MeetingDTO>> Update(int id, UpdateMeetingRequestDTO request, [FromQuery] SeriesScope scope = SeriesScope.This)
        {
            var result = await _meetingService.UpdateAsync(id, GetUserId(), User.IsInRole(nameof(Role.Admin)), GetExpectedRowVersion(), request, scope);
            Response.Headers.ETag = result.ETag;
            return Ok(result.Meeting);
        }

        // Điểm danh người tham dự (FR-MTG-13)
        // Dữ liệu con nên không cần If-Match.
        [HttpPut("{id:int}/attendance")]
        public async Task<ActionResult<List<MeetingParticipantDTO>>> UpdateAttendance(int id, UpdateAttendanceRequestDTO request)
        {
            return Ok(await _meetingService.UpdateAttendanceAsync(id, GetUserId(), IsAdmin(), request));
        }

        // Lấy các mục chương trình họp, theo thứ tự (FR-MTG-20)
        [HttpGet("{id:int}/agenda-items")]
        public async Task<ActionResult<List<MeetingAgendaItemDTO>>> GetAgendaItems(int id)
        {
            return Ok(await _meetingService.GetAgendaItemsAsync(id, GetUserId(), IsAdmin()));
        }

        // Thêm mục vào cuối chương trình họp (FR-MTG-20)
        // Dữ liệu con nên không cần If-Match.
        [HttpPost("{id:int}/agenda-items")]
        public async Task<ActionResult<MeetingAgendaItemDTO>> AddAgendaItem(int id, MeetingAgendaItemInputDTO request)
        {
            var item = await _meetingService.AddAgendaItemAsync(id, GetUserId(), IsAdmin(), request);
            return CreatedAtAction(nameof(GetAgendaItems), new { id }, item);
        }

        // Sửa mục chương trình (tiêu đề, người trình bày, thứ tự, đã thảo luận chưa) (FR-MTG-20)
        [HttpPut("{id:int}/agenda-items/{itemId:int}")]
        public async Task<ActionResult<MeetingAgendaItemDTO>> UpdateAgendaItem(int id, int itemId, UpdateAgendaItemRequestDTO request)
        {
            return Ok(await _meetingService.UpdateAgendaItemAsync(id, itemId, GetUserId(), IsAdmin(), request));
        }

        // Xóa một mục chương trình (FR-MTG-20)
        [HttpDelete("{id:int}/agenda-items/{itemId:int}")]
        public async Task<IActionResult> DeleteAgendaItem(int id, int itemId)
        {
            await _meetingService.DeleteAgendaItemAsync(id, itemId, GetUserId(), IsAdmin());
            return NoContent();
        }

        // Thêm người tham dự (theo từng người hoặc cả phòng ban). Người đang bận cuộc họp khác bị chặn (FR-MTG-02, 09, 22)
        // Dữ liệu con nên không cần If-Match.
        [HttpPost("{id:int}/participants")]
        public async Task<ActionResult<List<MeetingParticipantDTO>>> AddParticipants(int id, AddMeetingParticipantsRequestDTO request)
        {
            return Ok(await _meetingService.AddParticipantsAsync(id, GetUserId(), IsAdmin(), request));
        }

        // Xóa một người khỏi cuộc họp (FR-MTG-09)
        [HttpDelete("{id:int}/participants/{userId:int}")]
        public async Task<IActionResult> RemoveParticipant(int id, int userId)
        {
            await _meetingService.RemoveParticipantAsync(id, GetUserId(), IsAdmin(), userId);
            return NoContent();
        }

        // Người được mời nhận lời, từ chối hoặc chưa chắc (FR-MTG-06)
        // Dữ liệu con nên không cần If-Match.
        [HttpPut("{id:int}/response")]
        public async Task<IActionResult> Respond(int id, RespondToMeetingRequestDTO request)
        {
            await _meetingService.RespondAsync(id, GetUserId(), IsAdmin(), request);
            return NoContent();
        }

        // Bắt đầu họp, chuyển sang Đang họp. Chỉ được bấm từ 15 phút trước giờ họp (FR-MTG-19)
        // Bắt buộc If-Match.
        [HttpPost("{id:int}/start")]
        public async Task<ActionResult<MeetingDTO>> Start(int id)
        {
            return await RespondAsync(_meetingService.StartAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion()));
        }

        // Kết thúc cuộc họp, từ đó khóa agenda, biên bản và điểm danh (FR-MTG-19)
        // Bắt buộc If-Match.
        [HttpPost("{id:int}/close")]
        public async Task<ActionResult<MeetingDTO>> Close(int id)
        {
            return await RespondAsync(_meetingService.CloseAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion()));
        }

        // Mở lại cuộc họp đã kết thúc (FR-MTG-19)
        // Bắt buộc If-Match.
        [HttpPost("{id:int}/reopen")]
        public async Task<ActionResult<MeetingDTO>> Reopen(int id)
        {
            return await RespondAsync(_meetingService.ReopenAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion()));
        }

        // Hủy cuộc họp, bắt buộc có lý do; người tham dự nhận thông báo (FR-MTG-08)
        // Bắt buộc If-Match.
        [HttpPost("{id:int}/cancel")]
        public async Task<ActionResult<MeetingDTO>> Cancel(int id, CancelMeetingRequestDTO request)
        {
            return await RespondAsync(_meetingService.CancelAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion(), request));
        }

        // Gửi lời mời cho bản nháp, chuyển sang Đã lên lịch (FR-MTG-18)
        // Bắt buộc If-Match.
        [HttpPost("{id:int}/publish")]
        public async Task<ActionResult<MeetingDTO>> Publish(int id, [FromBody] PublishMeetingRequestDTO? request = null)
        {
            var result = await _meetingService.PublishAsync(id, GetUserId(), User.IsInRole(nameof(Role.Admin)), GetExpectedRowVersion(), request?.IgnoreWarnings ?? false);
            Response.Headers.ETag = result.ETag;
            return Ok(result.Meeting);
        }

        // Xóa hẳn bản nháp. Cuộc họp đã gửi lời mời thì phải hủy chứ không xóa (FR-MTG-18)
        // Bắt buộc If-Match.
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteDraft(int id)
        {
            await _meetingService.DeleteDraftAsync(id, GetUserId(), User.IsInRole(nameof(Role.Admin)), GetExpectedRowVersion());
            return NoContent();
        }

        // Xuất file .ics để thêm cuộc họp vào Google Calendar hoặc Outlook (FR-MTG-16)
        // Ai xem được cuộc họp thì tải được.
        [HttpGet("{id:int}/ics")]
        public async Task<IActionResult> ExportIcs(int id)
        {
            var content = await _meetingService.ExportIcsAsync(id, GetUserId(), IsAdmin());
            return File(System.Text.Encoding.UTF8.GetBytes(content), "text/calendar; charset=utf-8", $"meeting-{id}.ics");
        }

        // Người gọi có vai trò Admin hay không, để Service mở rộng phạm vi xem/sửa.
        private bool IsAdmin() => User.IsInRole(nameof(Role.Admin));

        // Trả 200 kèm chi tiết cuộc họp và ETag mới
        private async Task<ActionResult<MeetingDTO>> RespondAsync(Task<MeetingGetResult> action)
        {
            var result = await action;
            Response.Headers.ETag = result.ETag;
            return Ok(result.Meeting);
        }

        // Đọc header If-Match để lấy phiên bản (RowVersion) client đang giữ, dùng cho cơ chế chống ghi đè (optimistic concurrency).
        // ETag là chuỗi base64 của RowVersion 8 byte, có thể kèm dấu nháy và tiền tố W/ nên phải gỡ ra trước khi giải mã.
        // Thiếu header trả 428, giải mã không ra đúng 8 byte trả 400. Buffer 16 byte chỉ để chứa đủ kết quả, số byte thật lấy từ biến written.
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

        // Id người đang đăng nhập nằm trong claim "sub" của JWT. Claim thiếu hoặc không phải số thì coi như chưa đăng nhập (401).
        private int GetUserId()
        {
            return int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
                ? userId
                : throw new AppException(ErrorCodes.Unauthorized);
        }
    }
}
