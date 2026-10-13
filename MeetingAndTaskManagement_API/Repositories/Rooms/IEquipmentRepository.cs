using MeetingAndTaskManagement_API.Models.Domain;

namespace MeetingAndTaskManagement_API.Repositories.Rooms
{
    public interface IEquipmentRepository
    {
        // includeInactive = true thì lấy cả thiết bị đã ngưng dùng (trang quản trị)
        Task<List<Equipment>> GetAllAsync(bool includeInactive);
        // Bản không theo dõi thay đổi, chỉ để đọc
        Task<Equipment?> GetByIdAsync(int id);
        // Bản có theo dõi thay đổi, dùng khi sửa/ngưng dùng
        Task<Equipment?> GetTrackedByIdAsync(int id);
        // Kiểm tra trùng tên thiết bị; excludeId bỏ qua chính thiết bị đang sửa
        Task<bool> NameExistsAsync(string name, int? excludeId);
        void Add(Equipment equipment);
        Task SaveChangesAsync();
    }
}
