using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Projects;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Services.Projects
{
    // ETag là giá trị RowVersion của dự án, đã bọc dấu nháy kép (SRS 8.1)
    public record ProjectGetResult(ProjectDTO Project, string ETag);

    public interface IProjectService
    {
        Task<PagedResultDTO<ProjectListItemDTO>> GetListAsync(int userId, bool isAdmin, ProjectQueryDTO query);
        Task<ProjectGetResult> GetAsync(int id, int userId, bool isAdmin);
        Task<ProjectGetResult> CreateAsync(int userId, SaveProjectRequestDTO request);
        Task<ProjectGetResult> UpdateAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, SaveProjectRequestDTO request);
        Task<ProjectGetResult> ChangeStatusAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, ProjectStatus status);
        Task<ProjectGetResult> SetArchivedAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, bool archived);
        Task<ProjectProgressDTO> GetProgressAsync(int id, int userId, bool isAdmin);
        Task<List<ProjectMemberDTO>> GetMembersAsync(int id, int userId, bool isAdmin);
        Task<List<ProjectMemberDTO>> AddMembersAsync(int id, int userId, bool isAdmin, AddProjectMembersRequestDTO request);
        Task<List<ProjectMemberDTO>> ChangeMemberRoleAsync(int id, int userId, bool isAdmin, int memberUserId, ProjectRole role);
        Task RemoveMemberAsync(int id, int userId, bool isAdmin, int memberUserId);
    }
}
