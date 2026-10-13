using MeetingAndTaskManagement_API.Models.Domain;

namespace MeetingAndTaskManagement_API.Repositories.Users
{
    public interface IDepartmentRepository
    {
        // Tất cả phòng ban, không kèm trưởng phòng.
        Task<List<Department>> GetAllAsync();
        // Tất cả phòng ban kèm trưởng phòng.
        Task<List<Department>> GetAllWithManagersAsync();
        Task<Department?> GetByIdAsync(int id);
        Task<Department?> GetTrackedByIdAsync(int id);
        // Phòng ban do người này làm trưởng phòng, có theo dõi thay đổi.
        Task<List<Department>> GetTrackedByManagerIdAsync(int userId);
        // Thành viên trực tiếp của phòng ban (không gồm phòng con); includeInactive để lấy cả người đã vô hiệu.
        Task<List<AppUser>> GetMembersAsync(int departmentId, bool includeInactive);
        // Mã phòng ban đã tồn tại chưa (excludeId bỏ qua chính phòng đang sửa).
        Task<bool> CodeExistsAsync(string code, int? excludeId);
        // Có phòng ban con không.
        Task<bool> HasChildrenAsync(int id);
        // Có người đang hoạt động thuộc phòng ban không.
        Task<bool> HasActiveMembersAsync(int id);
        Task<AppUser?> GetUserAsync(int userId);
        void Add(Department department);
        Task SaveChangesAsync();
    }
}
