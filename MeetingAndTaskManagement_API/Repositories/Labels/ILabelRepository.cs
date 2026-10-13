using MeetingAndTaskManagement_API.Models.Domain;

namespace MeetingAndTaskManagement_API.Repositories.Labels
{
    public interface ILabelRepository
    {
        Task<List<Label>> GetAllAsync();
        Task<Label?> GetTrackedByIdAsync(int id);
        // Tên nhãn đã tồn tại chưa.
        Task<bool> NameExistsAsync(string name, int? excludeId);
        void Add(Label label);
        Task SaveChangesAsync();
    }
}
