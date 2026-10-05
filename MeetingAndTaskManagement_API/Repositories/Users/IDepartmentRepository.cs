using MeetingAndTaskManagement_API.Models.Domain;

namespace MeetingAndTaskManagement_API.Repositories.Users
{
    public interface IDepartmentRepository
    {
        Task<List<Department>> GetAllAsync();
    }
}
