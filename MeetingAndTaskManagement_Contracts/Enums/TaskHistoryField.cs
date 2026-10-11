namespace MeetingAndTaskManagement_Contracts.Enums
{
    // BR-TSK-09, SRS 7.3 bảng 22: các thuộc tính công việc được ghi lịch sử
    public enum TaskHistoryField
    {
        Title,
        Description,
        ProjectId,
        AssigneeId,
        StartDate,
        DueDate,
        Priority,
        Status,
        Progress,
        RequireApproval,
        Labels
    }
}
