namespace MeetingAndTaskManagement_API.Services.Users
{
    public interface IDepartmentService
    {
        Task<List<int>> GetManagedDepartmentIdsAsync(int userId);
    }
}
