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
        int PageSize);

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
        void Add(Room room);
        void RemoveEquipment(RoomEquipment roomEquipment);
        Task SaveChangesAsync();
    }
}
