using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Availability
{
    public class SQLAvailabilityRepository : IAvailabilityRepository
    {
        private static readonly MeetingStatus[] ActiveStatuses = { MeetingStatus.Scheduled, MeetingStatus.InProgress };

        private readonly AppDbContext _dbContext;

        public SQLAvailabilityRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        // Các khoảng bận của nhiều người trong khoảng thời gian: cuộc họp Đã lên lịch hoặc Đang họp mà họ chưa từ chối. Chỉ lấy giờ và phản hồi, không lấy tiêu đề để không lộ nội dung.
        public Task<List<AvailabilityRow>> GetRowsAsync(IReadOnlyCollection<int> userIds, DateTime fromUtc, DateTime toUtc)
        {
            return _dbContext.MeetingParticipants.AsNoTracking()
                .Where(p => userIds.Contains(p.UserId)
                    && p.Response != ParticipantResponse.Declined
                    && ActiveStatuses.Contains(p.Meeting.Status)
                    && p.Meeting.StartTime < toUtc && fromUtc < p.Meeting.EndTime)
                .OrderBy(p => p.Meeting.StartTime)
                .Select(p => new AvailabilityRow(p.UserId, p.Meeting.StartTime, p.Meeting.EndTime, p.Response))
                .ToListAsync();
        }
    }
}
