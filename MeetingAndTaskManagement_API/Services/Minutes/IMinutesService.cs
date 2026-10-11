using MeetingAndTaskManagement_Contracts.DTO.Minutes;

namespace MeetingAndTaskManagement_API.Services.Minutes
{
    // ETag là null khi cuộc họp chưa có biên bản (FR-MIN-05)
    public record MinutesResult(MinutesDTO Minutes, string? ETag);

    public interface IMinutesService
    {
        // FR-MIN-05: người xem được cuộc họp thì xem được biên bản
        Task<MinutesResult> GetAsync(int meetingId, int userId, bool isAdmin);

        // FR-MIN-01, BR-MIN-01: chủ trì hoặc thư ký, khi Đang họp. expectedRowVersion = null nghĩa là lần lưu đầu (If-None-Match: *)
        Task<MinutesResult> SaveAsync(int meetingId, int userId, bool isAdmin, byte[]? expectedRowVersion, SaveMinutesRequestDTO request);
    }
}
