using MeetingAndTaskManagement_Contracts.DTO.Users;

namespace MeetingAndTaskManagement_API.Services.Users
{
    public interface IDepartmentService
    {
        Task<List<int>> GetManagedDepartmentIdsAsync(int userId);
        Task<List<DepartmentTreeNodeDTO>> GetTreeAsync();
        Task<DepartmentDTO> GetAsync(int id);
        Task<List<DepartmentMemberDTO>> GetMembersAsync(int id, bool isAdmin);
        Task<DepartmentDTO> CreateAsync(SaveDepartmentRequestDTO request);
        Task<DepartmentDTO> UpdateAsync(int id, SaveDepartmentRequestDTO request);
        Task DeleteAsync(int id);
    }
}
