using MeetingAndTaskManagement_API.Models.Domain;

namespace MeetingAndTaskManagement_API.Repositories.Rooms
{
    public interface IEquipmentRepository
    {
        Task<List<Equipment>> GetAllAsync(bool includeInactive);
        Task<Equipment?> GetByIdAsync(int id);
        Task<Equipment?> GetTrackedByIdAsync(int id);
        Task<bool> NameExistsAsync(string name, int? excludeId);
        void Add(Equipment equipment);
        Task SaveChangesAsync();
    }
}
