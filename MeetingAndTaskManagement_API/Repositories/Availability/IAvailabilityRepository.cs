using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Repositories.Availability
{
    public record AvailabilityRow(int UserId, DateTime Start, DateTime End, ParticipantResponse Response);

    public interface IAvailabilityRepository
    {
        // BR-MTG-18: dòng tham dự (phản hồi Pending/Accepted/Tentative) của cuộc họp Scheduled/InProgress giao với [fromUtc, toUtc)
        Task<List<AvailabilityRow>> GetRowsAsync(IReadOnlyCollection<int> userIds, DateTime fromUtc, DateTime toUtc);
    }
}
