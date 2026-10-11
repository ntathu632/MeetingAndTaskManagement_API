namespace MeetingAndTaskManagement_Contracts.DTO.Tasks
{
    // Một mục checklist của công việc (FR-TSK-10)
    public class ChecklistItemDTO
    {
        public int Id { get; set; }
        public string Content { get; set; } = string.Empty;
        public bool IsDone { get; set; }
        public double SortOrder { get; set; }
    }
}
