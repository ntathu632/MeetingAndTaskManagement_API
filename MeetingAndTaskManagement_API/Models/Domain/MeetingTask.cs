namespace MeetingAndTaskManagement_API.Models.Domain
{
    // Việc cần làm sau họp: nguồn duy nhất của danh sách này (SRS 7.3 bảng 14). Công việc tạo trong cuộc họp có thêm Tasks.MeetingId;
    // công việc có sẵn được liên kết chỉ có dòng ở bảng này (BR-MIN-05, 06)
    public class MeetingTask
    {
        public int MeetingId { get; set; }
        public int TaskId { get; set; }
        public int LinkedBy { get; set; }
        public DateTime LinkedAt { get; set; }

        public Meeting Meeting { get; set; } = null!;
        public WorkTask Task { get; set; } = null!;
        public AppUser Linker { get; set; } = null!;
    }
}
