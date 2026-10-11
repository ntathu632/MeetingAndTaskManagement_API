namespace MeetingAndTaskManagement_Contracts.Enums
{
    // SRS 6.15: danh mục sự kiện thông báo; lưu dạng chuỗi (SRS 7.3 bảng 26)
    public static class NotificationTypes
    {
        public const string MeetingInvited = "MEETING_INVITED";
        public const string MeetingUpdated = "MEETING_UPDATED";
        public const string MeetingCancelled = "MEETING_CANCELLED";
        public const string MeetingDeclined = "MEETING_DECLINED";
        public const string MeetingReminder = "MEETING_REMINDER";
        public const string MeetingClosed = "MEETING_CLOSED";
        public const string MeetingGuestAdded = "MEETING_GUEST_ADDED";
        public const string MeetingRemoved = "MEETING_REMOVED";
        public const string MeetingOrganizerChanged = "MEETING_ORGANIZER_CHANGED";
        public const string TaskAssigned = "TASK_ASSIGNED";
        public const string TaskUpdated = "TASK_UPDATED";
        public const string TaskStatusChanged = "TASK_STATUS_CHANGED";
        public const string TaskReviewRequested = "TASK_REVIEW_REQUESTED";
        public const string TaskReviewed = "TASK_REVIEWED";
        public const string TaskCommented = "TASK_COMMENTED";
        public const string TaskMentioned = "TASK_MENTIONED";
        public const string TaskDueSoon = "TASK_DUE_SOON";
        public const string TaskOverdue = "TASK_OVERDUE";
        public const string ProjectMemberAdded = "PROJECT_MEMBER_ADDED";

        public static readonly IReadOnlyList<string> All = new[]
        {
            MeetingInvited, MeetingUpdated, MeetingCancelled, MeetingDeclined, MeetingReminder, MeetingClosed,
            MeetingGuestAdded, MeetingRemoved, MeetingOrganizerChanged, TaskAssigned, TaskUpdated, TaskStatusChanged,
            TaskReviewRequested, TaskReviewed, TaskCommented, TaskMentioned, TaskDueSoon, TaskOverdue, ProjectMemberAdded
        };

        // Loại có email mặc định Bật; các loại còn lại mặc định Tắt. Kênh trong ứng dụng mặc định Bật cho mọi loại
        private static readonly HashSet<string> EmailOnByDefault = new()
        {
            MeetingInvited, MeetingUpdated, MeetingCancelled, MeetingClosed, MeetingRemoved, MeetingOrganizerChanged,
            TaskAssigned, TaskReviewRequested, TaskOverdue
        };

        public static bool IsEmailOnByDefault(string type) => EmailOnByDefault.Contains(type);
    }
}
