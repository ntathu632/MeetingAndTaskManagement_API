namespace MeetingAndTaskManagement_Contracts.DTO.Tasks
{
    // Một bình luận của công việc (FR-TSK-11, BR-TSK-10)
    public class TaskCommentDTO
    {
        public int Id { get; set; }
        public TaskUserDTO User { get; set; } = new();
        public string Content { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime? EditedAt { get; set; }
        // Người được nhắc tên và xem được công việc
        public List<TaskUserDTO> Mentions { get; set; } = new();
        // Chỉ người viết sửa, xóa bình luận của mình; dự án đã lưu trữ thì không (SRS 3B.3, BR-PRJ-05)
        public bool CanEdit { get; set; }
    }
}
