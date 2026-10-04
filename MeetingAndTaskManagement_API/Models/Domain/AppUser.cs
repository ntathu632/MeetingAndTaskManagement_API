using MeetingAndTaskManagement_API.Models.Domain.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace MeetingAndTaskManagement_API.Models.Domain
{
    public class AppUser : IdentityUser<int>, IAuditableEntity
    {
        public const int DefaultMeetingReminderMinutes = 15;

        public string FullName { get; set; } = string.Empty;
        public string? Position { get; set; }
        public string? AvatarPath { get; set; }
        public int? DepartmentId { get; set; }
        public bool IsActive { get; set; } = true;
        public bool MustChangePassword { get; set; } = true;
        public int MeetingReminderMinutes { get; set; } = DefaultMeetingReminderMinutes;
        public bool IsAnonymized { get; set; }
        public DateTime? AnonymizedAt { get; set; }

        public DateTime CreatedAt { get; set; }
        // Tài khoản Admin khởi tạo không có người tạo (SRS 7.3 bảng 1)
        public int? CreatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedBy { get; set; }

        public Department? Department { get; set; }
    }
}
