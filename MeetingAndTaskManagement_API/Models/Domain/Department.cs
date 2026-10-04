using MeetingAndTaskManagement_API.Models.Domain.Interfaces;

namespace MeetingAndTaskManagement_API.Models.Domain
{
    public class Department : IAuditableEntity, ISoftDeletable
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int? ParentId { get; set; }
        public int? ManagerId { get; set; }

        public DateTime CreatedAt { get; set; }
        public int CreatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedBy { get; set; }
        public bool IsDeleted { get; set; }

        public Department? Parent { get; set; }
        public ICollection<Department> Children { get; set; } = new List<Department>();
        public AppUser? Manager { get; set; }
        public ICollection<AppUser> Members { get; set; } = new List<AppUser>();
    }
}
