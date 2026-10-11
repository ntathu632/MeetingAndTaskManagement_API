namespace MeetingAndTaskManagement_Contracts.DTO.Notifications
{
    // GET /notifications (FR-NTF-01). SRS 8.1: page mặc định 1, pageSize mặc định 20, tối đa 100
    public class NotificationQueryDTO
    {
        public const int DefaultPageSize = 20;
        public const int MaxPageSize = 100;

        public bool UnreadOnly { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = DefaultPageSize;
    }
}
