namespace MeetingAndTaskManagement_Contracts.DTO.Minutes
{
    // PUT /meetings/{id}/minutes (FR-MIN-01, BR-MIN-04). Nội dung HTML được làm sạch trước khi lưu
    public class SaveMinutesRequestDTO
    {
        public const int MaxContentLength = 200_000;
        public const int MaxConclusionLength = 4000;

        public string? Content { get; set; }
        // Văn bản thường
        public string? Conclusion { get; set; }
    }
}
