namespace MeetingAndTaskManagement_Contracts.Enums
{
    // BR-MTG-14, bảng 6.12: Nháp, Đã lên lịch, Đang họp, Đã kết thúc, Đã hủy
    public enum MeetingStatus
    {
        Draft,
        Scheduled,
        InProgress,
        Closed,
        Cancelled
    }
}
