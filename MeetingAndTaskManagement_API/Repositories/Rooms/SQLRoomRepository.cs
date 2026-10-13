using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Rooms
{
    public class SQLRoomRepository : IRoomRepository
    {
        private readonly AppDbContext _dbContext;

        public SQLRoomRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        // Danh sách phòng có lọc theo từ khóa, trạng thái, sức chứa tối thiểu, địa điểm, thiết bị; có phân trang.
        public async Task<(List<Room> Items, int TotalItems)> SearchAsync(RoomSearchCriteria criteria)
        {
            var query = _dbContext.Rooms.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(criteria.Keyword))
            {
                var keyword = criteria.Keyword.Trim();
                query = query.Where(r => r.Name.Contains(keyword) || (r.Location != null && r.Location.Contains(keyword)));
            }
            if (criteria.IsActive != null)
            {
                query = query.Where(r => r.IsActive == criteria.IsActive);
            }
            if (criteria.MinCapacity != null)
            {
                query = query.Where(r => r.Capacity >= criteria.MinCapacity);
            }
            if (!string.IsNullOrWhiteSpace(criteria.Location))
            {
                query = query.Where(r => r.Location == criteria.Location.Trim());
            }
            // Phòng phải có đủ mọi thiết bị yêu cầu
            foreach (var equipmentId in criteria.EquipmentIds.Distinct())
            {
                var id = equipmentId;
                query = query.Where(r => r.RoomEquipments.Any(re => re.EquipmentId == id));
            }

            var totalItems = await query.CountAsync();

            var ordered = criteria.SortBy == RoomSortField.Capacity
                ? query.OrderBy(r => r.Capacity).ThenBy(r => r.Name)
                : query.OrderBy(r => r.Name);

            var items = await ordered
                .ThenBy(r => r.Id)
                .Skip((criteria.Page - 1) * criteria.PageSize)
                .Take(criteria.PageSize)
                .Include(r => r.RoomEquipments).ThenInclude(re => re.Equipment)
                .ToListAsync();

            return (items, totalItems);
        }

        public Task<Room?> GetByIdAsync(int id)
        {
            return _dbContext.Rooms.AsNoTracking()
                .Include(r => r.RoomEquipments).ThenInclude(re => re.Equipment)
                .FirstOrDefaultAsync(r => r.Id == id);
        }

        // Phòng có theo dõi thay đổi, dùng khi sửa (kèm danh sách thiết bị của phòng).
        public Task<Room?> GetTrackedByIdAsync(int id)
        {
            return _dbContext.Rooms
                .Include(r => r.RoomEquipments)
                .FirstOrDefaultAsync(r => r.Id == id);
        }

        public Task<bool> NameExistsAsync(string name, int? excludeId)
        {
            return _dbContext.Rooms.AnyAsync(r => r.Name == name && (excludeId == null || r.Id != excludeId));
        }

        // Còn cuộc họp tương lai đang dùng phòng này không. Có thì không cho ngừng hoạt động.
        public Task<bool> HasFutureScheduledMeetingsAsync(int roomId, DateTime nowUtc)
        {
            return _dbContext.Meetings.AnyAsync(m => m.RoomId == roomId && m.Status == MeetingStatus.Scheduled && m.StartTime > nowUtc);
        }

        // Phòng từng được dùng cho cuộc họp nào chưa. Có rồi thì không cho xóa, chỉ cho ngừng dùng.
        public Task<bool> HasAnyMeetingAsync(int roomId)
        {
            return _dbContext.Meetings.AnyAsync(m => m.RoomId == roomId);
        }

        public Task<List<Equipment>> GetEquipmentByIdsAsync(List<int> ids)
        {
            return _dbContext.Equipment.AsNoTracking().Where(e => ids.Contains(e.Id)).ToListAsync();
        }

        // Các trạng thái đang chiếm phòng (Nháp và Đã hủy thì không).
        private static readonly MeetingStatus[] RoomHoldingStatuses = { MeetingStatus.Scheduled, MeetingStatus.InProgress, MeetingStatus.Closed };

        // Các cuộc họp chiếm phòng và giao với khoảng ngày cần xem, theo thứ tự thời gian.
        public Task<List<Meeting>> GetScheduleAsync(int roomId, DateTime fromUtc, DateTime toUtc)
        {
            return _dbContext.Meetings.AsNoTracking()
                .Include(m => m.Organizer)
                .Include(m => m.Participants)
                .Where(m => m.RoomId == roomId && RoomHoldingStatuses.Contains(m.Status) && m.StartTime < toUtc && fromUtc < m.EndTime)
                .OrderBy(m => m.StartTime).ThenBy(m => m.Id)
                .ToListAsync();
        }

        // Tìm phòng trống: phòng đang hoạt động, không có cuộc họp nào chiếm trong khung giờ, rồi lọc thêm sức chứa, địa điểm, thiết bị. Phòng nhỏ nhất đủ dùng xếp trước.
        public async Task<(List<Room> Items, int TotalItems)> SearchAvailableAsync(DateTime startUtc, DateTime endUtc, int? minCapacity, List<int> equipmentIds, int page, int pageSize, string? location = null)
        {
            var query = _dbContext.Rooms.AsNoTracking()
                .Where(r => r.IsActive
                    && !_dbContext.Meetings.Any(m => m.RoomId == r.Id && RoomHoldingStatuses.Contains(m.Status) && m.StartTime < endUtc && startUtc < m.EndTime));

            if (minCapacity != null)
            {
                query = query.Where(r => r.Capacity >= minCapacity);
            }
            if (!string.IsNullOrWhiteSpace(location))
            {
                query = query.Where(r => r.Location == location);
            }
            foreach (var equipmentId in equipmentIds.Distinct())
            {
                var id = equipmentId;
                query = query.Where(r => r.RoomEquipments.Any(re => re.EquipmentId == id));
            }

            var totalItems = await query.CountAsync();
            var items = await query
                .OrderBy(r => r.Capacity).ThenBy(r => r.Name).ThenBy(r => r.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Include(r => r.RoomEquipments).ThenInclude(re => re.Equipment)
                .ToListAsync();

            return (items, totalItems);
        }

        public void Add(Room room)
        {
            _dbContext.Rooms.Add(room);
        }

        public void RemoveEquipment(RoomEquipment roomEquipment)
        {
            _dbContext.RoomEquipments.Remove(roomEquipment);
        }

        public Task SaveChangesAsync()
        {
            return _dbContext.SaveChangesAsync();
        }
    }
}
