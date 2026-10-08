using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Meetings;

namespace MeetingAndTaskManagement_API.Services.Meetings
{
    // ETag là giá trị RowVersion của cuộc họp, đã bọc dấu nháy kép (SRS 8.1)
    public record MeetingCreateResult(MeetingCreatedDTO Meeting, string ETag);

    public record MeetingGetResult(MeetingDTO Meeting, string ETag);

    public interface IMeetingService
    {
        Task<MeetingCreateResult> CreateAsync(int organizerId, CreateMeetingRequestDTO request);
        Task<MeetingGetResult> GetAsync(int id, int userId, bool isAdmin);
        Task<MeetingGetResult> StartAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion);
        Task<MeetingGetResult> CloseAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion);
        Task<MeetingGetResult> ReopenAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion);
        Task<MeetingGetResult> CancelAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, CancelMeetingRequestDTO request);
        Task<MeetingGetResult> PublishAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion);
        Task DeleteDraftAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion);
        Task<MeetingGetResult> UpdateAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, UpdateMeetingRequestDTO request);
        Task<PagedResultDTO<MeetingListItemDTO>> GetListAsync(int userId, bool isAdmin, MeetingQueryDTO query);
    }
}
