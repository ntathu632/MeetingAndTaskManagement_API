using MeetingAndTaskManagement_API.Models.Domain;

namespace MeetingAndTaskManagement_API.Repositories.System
{
    public interface ISystemSettingRepository
    {
        // Không theo dõi thay đổi
        Task<List<SystemSetting>> GetAllAsync();
        // Có theo dõi thay đổi
        Task<List<SystemSetting>> GetAllTrackedAsync();
        void Add(SystemSetting setting);
        Task SaveChangesAsync();
    }
}
