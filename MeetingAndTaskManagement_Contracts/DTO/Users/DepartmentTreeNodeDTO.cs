namespace MeetingAndTaskManagement_Contracts.DTO.Users
{
    // FR-USR-11: một nút của cây phòng ban, kèm tên trưởng phòng
    public class DepartmentTreeNodeDTO
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int? ManagerId { get; set; }
        public string? ManagerName { get; set; }
        public List<DepartmentTreeNodeDTO> Children { get; set; } = new();
    }
}
