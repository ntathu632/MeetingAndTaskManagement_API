using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Dashboard
{
    public class SQLDashboardRepository : IDashboardRepository
    {
        // Trạng thái đang chiếm phòng.
        private static readonly MeetingStatus[] HoldingStatuses = { MeetingStatus.Scheduled, MeetingStatus.InProgress, MeetingStatus.Closed };

        private readonly AppDbContext _dbContext;

        public SQLDashboardRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        // Phòng đang hoạt động kèm tên thiết bị. Lấy ra dạng ẩn danh trước rồi mới dựng DashboardRoomRow vì EF không dựng record có danh sách con trực tiếp trong câu Select.
        public async Task<List<DashboardRoomRow>> GetActiveRoomsAsync()
        {
            var rooms = await _dbContext.Rooms.AsNoTracking()
                .Where(r => r.IsActive)
                .OrderBy(r => r.Name)
                .Select(r => new { r.Id, r.Name, r.Capacity, r.Location, r.ImageFile, Equipment = r.RoomEquipments.Select(e => e.Equipment.Name).OrderBy(n => n).ToList() })
                .ToListAsync();
            return rooms.Select(r => new DashboardRoomRow(r.Id, r.Name, r.Capacity, r.Location, r.ImageFile, r.Equipment)).ToList();
        }

        // Thiết bị đang dùng, cho ô lọc theo thiết bị.
        public async Task<List<(int Id, string Name)>> GetActiveEquipmentAsync()
        {
            var items = await _dbContext.Equipment.AsNoTracking()
                .Where(e => e.IsActive)
                .OrderBy(e => e.Name)
                .Select(e => new { e.Id, e.Name })
                .ToListAsync();
            return items.Select(e => (e.Id, e.Name)).ToList();
        }

        // Các lượt đang giữ phòng trong khoảng thời gian, để tính phòng nào trống/bận.
        public Task<List<RoomBookingRow>> GetRoomBookingsAsync(DateTime fromUtc, DateTime toUtc)
        {
            return _dbContext.Meetings.AsNoTracking()
                .Where(m => m.RoomId != null && HoldingStatuses.Contains(m.Status) && m.StartTime < toUtc && fromUtc < m.EndTime)
                .Select(m => new RoomBookingRow(m.RoomId!.Value, m.StartTime, m.EndTime))
                .ToListAsync();
        }

        // Cuộc họp của tôi trong khoảng thời gian: cuộc họp thật (không phải đặt phòng thuần) mà tôi chưa từ chối, theo giờ bắt đầu.
        public Task<List<MyMeetingRow>> GetMyMeetingsAsync(int userId, DateTime fromUtc, DateTime toUtc)
        {
            return _dbContext.Meetings.AsNoTracking()
                .Where(m => !m.IsRoomBooking && HoldingStatuses.Contains(m.Status) && m.StartTime < toUtc && fromUtc < m.EndTime
                    && m.Participants.Any(p => p.UserId == userId && p.Response != ParticipantResponse.Declined))
                .OrderBy(m => m.StartTime).ThenBy(m => m.Id)
                .Select(m => new MyMeetingRow(
                    m.Id, m.Title, m.StartTime, m.EndTime,
                    m.Room == null ? null : m.Room.Name,
                    m.Project == null ? null : m.Project.Name,
                    m.Organizer.Department == null ? null : m.Organizer.Department.Name))
                .ToListAsync();
        }
    }
}
