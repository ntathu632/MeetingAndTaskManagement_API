namespace MeetingAndTaskManagement_Contracts.DTO.Minutes
{
    // GET /meetings/{id}/minutes (FR-MIN-05): chưa có biên bản thì Content và Conclusion = null
    public class MinutesDTO
    {
        public int MeetingId { get; set; }
        // HTML đã làm sạch (BR-MIN-04)
        public string? Content { get; set; }
        public string? Conclusion { get; set; }
        public DateTime? UpdatedAt { get; set; }
        // Người đang xem soạn được biên bản lúc này không (chủ trì hoặc thư ký, khi Đang họp)
        public bool CanEdit { get; set; }
    }
}
