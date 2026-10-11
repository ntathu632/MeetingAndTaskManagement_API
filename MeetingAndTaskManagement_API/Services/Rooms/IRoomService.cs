using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Rooms;

namespace MeetingAndTaskManagement_API.Services.Rooms
{
    public interface IRoomService
    {
        Task<PagedResultDTO<RoomDTO>> GetListAsync(RoomQueryDTO query, bool isAdmin);
        Task<RoomDTO> GetAsync(int id, bool isAdmin);
        // FR-ROOM-03, FR-ROOM-04
        Task<List<RoomScheduleItemDTO>> GetScheduleAsync(int id, RoomScheduleQueryDTO query, int userId, bool isAdmin);
        Task<PagedResultDTO<RoomDTO>> FindAvailableAsync(RoomAvailabilityQueryDTO query);
        Task<RoomDTO> CreateAsync(SaveRoomRequestDTO request);
        Task<RoomDTO> UpdateAsync(int id, SaveRoomRequestDTO request);
        Task<RoomDTO> SetActiveAsync(int id, bool isActive);
        Task DeleteAsync(int id);
    }
}
