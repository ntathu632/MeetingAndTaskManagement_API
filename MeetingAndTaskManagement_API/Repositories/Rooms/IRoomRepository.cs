using MeetingAndTaskManagement_API.Models.Domain;

namespace MeetingAndTaskManagement_API.Repositories.Rooms
{
    public enum RoomSortField
    {
        Name,
        Capacity
    }

    public record RoomSearchCriteria(
        string? Keyword,
        bool? IsActive,
        int? MinCapacity,
        List<int> EquipmentIds,
        RoomSortField SortBy,
        int Page,
        int PageSize,
        string? Location = null);

    public interface IRoomRepository
    {
        Task<(List<Room> Items, int TotalItems)> SearchAsync(RoomSearchCriteria criteria);
        // Kèm RoomEquipments và Equipment
        Task<Room?> GetByIdAsync(int id);
        Task<Room?> GetTrackedByIdAsync(int id);
        Task<bool> NameExistsAsync(string name, int? excludeId);
        // BR-ROOM-02: còn cuộc họp Đã lên lịch bắt đầu sau thời điểm nowUtc dùng phòng này
        Task<bool> HasFutureScheduledMeetingsAsync(int roomId, DateTime nowUtc);
        // BR-ROOM-02: đã từng có cuộc họp (mọi trạng thái) dùng phòng này
        Task<bool> HasAnyMeetingAsync(int roomId);
        Task<List<Equipment>> GetEquipmentByIdsAsync(List<int> ids);
        // FR-ROOM-03: cuộc họp giữ phòng (Scheduled, InProgress, Closed) giao với khoảng [fromUtc, toUtc), kèm người tổ chức và người tham dự; sớm nhất trước
        Task<List<Meeting>> GetScheduleAsync(int roomId, DateTime fromUtc, DateTime toUtc);
        // FR-ROOM-04: phòng đang hoạt động, trống trong khung giờ, đủ sức chứa và thiết bị; sức chứa tăng dần
        Task<(List<Room> Items, int TotalItems)> SearchAvailableAsync(DateTime startUtc, DateTime endUtc, int? minCapacity, List<int> equipmentIds, int page, int pageSize, string? location = null);
        void Add(Room room);
        void RemoveEquipment(RoomEquipment roomEquipment);
        Task SaveChangesAsync();
    }
}
