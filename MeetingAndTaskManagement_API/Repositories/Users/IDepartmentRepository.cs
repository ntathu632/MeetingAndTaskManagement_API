using MeetingAndTaskManagement_API.Models.Domain;

namespace MeetingAndTaskManagement_API.Repositories.Users
{
    public interface IDepartmentRepository
    {
        Task<List<Department>> GetAllAsync();
        Task<List<Department>> GetAllWithManagersAsync();
        Task<Department?> GetByIdAsync(int id);
        Task<Department?> GetTrackedByIdAsync(int id);
        Task<List<Department>> GetTrackedByManagerIdAsync(int userId);
        Task<List<AppUser>> GetMembersAsync(int departmentId, bool includeInactive);
        Task<bool> CodeExistsAsync(string code, int? excludeId);
        Task<bool> HasChildrenAsync(int id);
        Task<bool> HasActiveMembersAsync(int id);
        Task<AppUser?> GetUserAsync(int userId);
        void Add(Department department);
        Task SaveChangesAsync();
    }
}
