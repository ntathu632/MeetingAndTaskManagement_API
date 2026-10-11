namespace MeetingAndTaskManagement_Contracts.DTO.Tasks
{
    // Một người theo dõi công việc (FR-TSK-12)
    public class TaskWatcherDTO
    {
        public int UserId { get; set; }
        // Người đã vô hiệu kèm "(đã vô hiệu)", người đã ẩn danh hóa hiển thị "Người dùng đã xóa" (BR-GEN-03)
        public string FullName { get; set; } = string.Empty;
        public DateTime AddedAt { get; set; }
    }
}
