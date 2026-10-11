namespace MeetingAndTaskManagement_API.Models.Domain
{
    // Bảng CommentMentions (SRS 7.3 bảng 21): người được nhắc tên trong bình luận, khóa chính (CommentId, UserId)
    public class CommentMention
    {
        public int CommentId { get; set; }
        public int UserId { get; set; }

        public TaskComment Comment { get; set; } = null!;
        public AppUser User { get; set; } = null!;
    }
}
