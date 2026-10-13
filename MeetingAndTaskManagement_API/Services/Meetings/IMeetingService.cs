using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Meetings;

namespace MeetingAndTaskManagement_API.Services.Meetings
{
    // ETag là giá trị RowVersion của cuộc họp, đã bọc dấu nháy kép (SRS 8.1)
    public record MeetingCreateResult(MeetingCreatedDTO Meeting, string ETag);

    public record MeetingGetResult(MeetingDTO Meeting, string ETag);

    public interface IMeetingService
    {
        Task<MeetingCreateResult> CreateAsync(int organizerId, CreateMeetingRequestDTO request, bool isAdmin = false);

        // BR-MTG-22: hoàn tất lượt giữ phòng thành cuộc họp (thay đúng lượt giữ đó, giờ và phòng lấy từ lượt giữ)
        Task<MeetingCreateResult> CompleteBookingAsync(int bookingId, int userId, bool isAdmin, CreateMeetingRequestDTO request);

        // BR-MTG-22: lượt giữ phòng còn hạn của người dùng (tối đa một), để thẻ nhắc ở giao diện biết đường quay lại hoàn tất
        Task<List<MeetingHoldDTO>> GetMyHoldAsync(int userId);

        // BR-MTG-23: cuộc họp sắp tới giờ mà người dùng có quyền bắt đầu (thẻ nhắc nổi)
        Task<List<MeetingStartReminderDTO>> GetMyStartRemindersAsync(int userId);

        // BR-MTG-23: tự hủy cuộc họp quá 15 phút sau giờ bắt đầu mà chưa ai mở, lý do "Người chủ trì vắng mặt"; tác vụ nền gọi mỗi 30 giây
        Task<int> CancelNoShowMeetingsAsync();
        Task<int> CloseOverdueMeetingsAsync();

        // Nhả các lượt giữ phòng quá hạn; tác vụ nền gọi mỗi 30 giây
        Task<int> ReleaseExpiredHoldsAsync();
        Task<MeetingCheckResultDTO> CheckAsync(int organizerId, CreateMeetingRequestDTO request, bool isAdmin = false);
        Task<MeetingGetResult> GetAsync(int id, int userId, bool isAdmin);
        Task<List<MeetingParticipantDTO>> UpdateAttendanceAsync(int id, int userId, bool isAdmin, UpdateAttendanceRequestDTO request);
        Task<List<MeetingAgendaItemDTO>> GetAgendaItemsAsync(int id, int userId, bool isAdmin);
        Task<MeetingAgendaItemDTO> AddAgendaItemAsync(int id, int userId, bool isAdmin, MeetingAgendaItemInputDTO request);
        Task<MeetingAgendaItemDTO> UpdateAgendaItemAsync(int id, int itemId, int userId, bool isAdmin, UpdateAgendaItemRequestDTO request);
        Task DeleteAgendaItemAsync(int id, int itemId, int userId, bool isAdmin);
        Task<List<MeetingParticipantDTO>> AddParticipantsAsync(int id, int userId, bool isAdmin, AddMeetingParticipantsRequestDTO request);
        Task RemoveParticipantAsync(int id, int userId, bool isAdmin, int participantUserId);
        Task RespondAsync(int id, int userId, bool isAdmin, RespondToMeetingRequestDTO request);
        Task<MeetingGetResult> StartAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion);
        Task<MeetingGetResult> CloseAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion);
        Task<MeetingGetResult> ReopenAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion);
        Task<MeetingGetResult> CancelAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, CancelMeetingRequestDTO request);
        Task<MeetingGetResult> PublishAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, bool ignoreWarnings = false);
        Task DeleteDraftAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion);
        Task<MeetingGetResult> UpdateAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, UpdateMeetingRequestDTO request, SeriesScope scope = SeriesScope.This);
        Task<PagedResultDTO<MeetingListItemDTO>> GetListAsync(int userId, bool isAdmin, MeetingQueryDTO query);
        // FR-MTG-16: nội dung file .ics
        Task<string> ExportIcsAsync(int id, int userId, bool isAdmin);
    }
}
