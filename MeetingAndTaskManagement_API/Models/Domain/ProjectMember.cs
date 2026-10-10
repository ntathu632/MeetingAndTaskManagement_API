using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Models.Domain
{
    public class ProjectMember
    {
        public int ProjectId { get; set; }
        public int UserId { get; set; }
        public ProjectRole ProjectRole { get; set; }
        public DateTime JoinedAt { get; set; }

        public Project Project { get; set; } = null!;
        public AppUser User { get; set; } = null!;
    }
}
