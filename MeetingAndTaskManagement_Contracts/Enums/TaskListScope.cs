namespace MeetingAndTaskManagement_Contracts.Enums
{
    // GET /tasks?scope= (FR-TSK-08). Phạm vi "theo dõi" (watching) làm cùng người theo dõi, FR-TSK-12
    public enum TaskListScope
    {
        Mine,
        Assigned,
        Project,
        Meeting
    }
}
