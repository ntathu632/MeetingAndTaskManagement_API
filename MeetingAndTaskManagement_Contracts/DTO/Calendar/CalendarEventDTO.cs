using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Calendar
{
    public static class CalendarEventKinds
    {
        public const string Meeting = "Meeting";
        public const string RoomBooking = "RoomBooking";
        public const string Task = "Task";
    }

    // Một sự kiện trên lịch cá nhân: cuộc họp hoặc hạn chót công việc (FR-CAL-01). Đủ dữ liệu để hiển thị tóm tắt mà không gọi thêm API (FR-CAL-02)
    public class CalendarEventDTO
    {
        // "m-5" hoặc "t-3", duy nhất trong một kết quả
        public string Id { get; set; } = string.Empty;
        // Meeting hoặc Task
        public string Kind { get; set; } = string.Empty;
        public int EntityId { get; set; }
        public string Title { get; set; } = string.Empty;
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        // Hạn chót công việc là sự kiện cả ngày
        public bool AllDay { get; set; }
        // Đường dẫn trang chi tiết (MVC)
        public string Link { get; set; } = string.Empty;

        // Cuộc họp
        public MeetingStatus? MeetingStatus { get; set; }
        public MeetingType? MeetingType { get; set; }
        public string? RoomName { get; set; }
        public string? OnlineLink { get; set; }
        // Phản hồi của chính người xem
        public ParticipantResponse? MyResponse { get; set; }
        public bool IsPrivate { get; set; }
        // Người xem được dời giờ cuộc họp bằng kéo thả (FR-CAL-03)
        public bool CanMove { get; set; }

        // Công việc
        public WorkTaskStatus? TaskStatus { get; set; }
        public TaskPriority? TaskPriority { get; set; }
        public DateOnly? DueDate { get; set; }
        public bool IsOverdue { get; set; }
    }
}
