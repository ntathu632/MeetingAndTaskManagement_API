namespace MeetingAndTaskManagement_Contracts.Enums
{
    // SRS 7.3 bảng 17, bảng chuyển trạng thái 6.14. Đặt tên WorkTaskStatus vì TaskStatus trùng System.Threading.Tasks.TaskStatus
    public enum WorkTaskStatus
    {
        Todo,
        InProgress,
        Review,
        Done,
        Cancelled
    }
}
