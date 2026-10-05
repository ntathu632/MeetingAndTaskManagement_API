namespace MeetingAndTaskManagement_Contracts.DTO.Users
{
    public class DepartmentDTO
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int? ParentId { get; set; }
        public string? ParentName { get; set; }
        public int? ManagerId { get; set; }
        public string? ManagerName { get; set; }
    }
}
