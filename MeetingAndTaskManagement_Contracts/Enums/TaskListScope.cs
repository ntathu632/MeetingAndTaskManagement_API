namespace MeetingAndTaskManagement_Contracts.Enums
{
    // GET /tasks?scope= (FR-TSK-08)
    public enum TaskListScope
    {
        Mine,
        Assigned,
        Project,
        Meeting,
        // Công việc người dùng đang theo dõi (FR-TSK-12)
        Watching
    }
}
