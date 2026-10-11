using MeetingAndTaskManagement_API.Models.Domain.Interfaces;

namespace MeetingAndTaskManagement_API.Models.Domain
{
    // Bảng TaskComments (SRS 7.3 bảng 20, BR-TSK-10): bình luận văn bản thường, xóa mềm
    public class TaskComment : ISoftDeletable
    {
        public int Id { get; set; }
        public int TaskId { get; set; }
        // Người viết
        public int UserId { get; set; }
        public string Content { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        // Có giá trị thì hiển thị "(đã sửa)"
        public DateTime? EditedAt { get; set; }
        public bool IsDeleted { get; set; }

        public WorkTask Task { get; set; } = null!;
        public AppUser User { get; set; } = null!;
        public ICollection<CommentMention> Mentions { get; set; } = new List<CommentMention>();
    }
}
