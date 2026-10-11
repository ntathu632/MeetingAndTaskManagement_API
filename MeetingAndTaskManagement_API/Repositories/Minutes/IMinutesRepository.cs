using MeetingAndTaskManagement_API.Models.Domain;

namespace MeetingAndTaskManagement_API.Repositories.Minutes
{
    public interface IMinutesRepository
    {
        // Có theo dõi thay đổi, để cập nhật; null khi cuộc họp chưa có biên bản
        Task<MeetingMinutes?> GetByMeetingIdAsync(int meetingId);
        void Add(MeetingMinutes minutes);
        // Bản ghi đã bị người khác sửa (RowVersion không khớp), hoặc hai người cùng tạo biên bản đầu tiên, thì ném ConcurrencyConflictException
        Task SaveChangesAsync();
    }
}
