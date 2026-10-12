namespace MeetingAndTaskManagement_API.Models.Domain
{
    // Bảng TaskLabels (SRS 7.3 bảng 24): gắn nhãn vào công việc, khóa chính (TaskId, LabelId)
    public class TaskLabel
    {
        public int TaskId { get; set; }
        public int LabelId { get; set; }

        public WorkTask Task { get; set; } = null!;
        public Label Label { get; set; } = null!;
    }
}
