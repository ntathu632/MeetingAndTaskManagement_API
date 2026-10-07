using MeetingAndTaskManagement_Contracts.DTO.Rooms;

namespace MeetingAndTaskManagement_API.Services.Rooms
{
    public interface IEquipmentService
    {
        Task<List<EquipmentDTO>> GetAllAsync(bool includeInactive);
        Task<EquipmentDTO> GetAsync(int id);
        Task<EquipmentDTO> CreateAsync(SaveEquipmentRequestDTO request);
        Task<EquipmentDTO> UpdateAsync(int id, SaveEquipmentRequestDTO request);
        Task<EquipmentDTO> SetActiveAsync(int id, bool isActive);
    }
}
