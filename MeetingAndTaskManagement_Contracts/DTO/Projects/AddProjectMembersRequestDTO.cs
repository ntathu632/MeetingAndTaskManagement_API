using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Projects
{
    // POST /projects/{id}/members (FR-PRJ-04). Người đã là thành viên được bỏ qua
    public class AddProjectMembersRequestDTO
    {
        [MinLength(1, ErrorMessage = "Vui lòng chọn ít nhất một người")]
        public List<int> UserIds { get; set; } = new();

        public ProjectRole ProjectRole { get; set; } = ProjectRole.Member;
    }
}
