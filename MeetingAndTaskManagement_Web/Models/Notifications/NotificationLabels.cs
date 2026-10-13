using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Web.Models.Notifications
{
    // Nhãn tiếng Việt của từng loại thông báo (SRS 6.15) cho màn hình cài đặt
    public static class NotificationLabels
    {
        public static string Type(string type) => type switch
        {
            NotificationTypes.MeetingInvited => "Được mời vào cuộc họp",
            NotificationTypes.MeetingUpdated => "Cuộc họp được sửa",
            NotificationTypes.MeetingCancelled => "Cuộc họp bị hủy",
            NotificationTypes.MeetingDeclined => "Người tham dự từ chối họp",
            NotificationTypes.MeetingReminder => "Nhắc trước giờ họp",
            NotificationTypes.MeetingClosed => "Cuộc họp kết thúc",
            NotificationTypes.MeetingGuestAdded => "Người tham dự mời thêm khách",
            NotificationTypes.MeetingRemoved => "Bị xóa khỏi cuộc họp",
            NotificationTypes.MeetingOrganizerChanged => "Nhận quyền tổ chức cuộc họp",
            NotificationTypes.TaskAssigned => "Được giao công việc",
            NotificationTypes.TaskUpdated => "Công việc được sửa",
            NotificationTypes.TaskStatusChanged => "Công việc đổi trạng thái",
            NotificationTypes.TaskReviewRequested => "Công việc chờ duyệt",
            NotificationTypes.TaskReviewed => "Công việc được duyệt hoặc trả lại",
            NotificationTypes.TaskCommented => "Bình luận mới trong công việc",
            NotificationTypes.TaskMentioned => "Được nhắc tên trong bình luận",
            NotificationTypes.TaskDueSoon => "Công việc sắp đến hạn",
            NotificationTypes.TaskOverdue => "Công việc quá hạn",
            NotificationTypes.ProjectMemberAdded => "Được thêm vào dự án",
            _ => type
        };
    }
}
