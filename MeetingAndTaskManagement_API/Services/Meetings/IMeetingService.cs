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
