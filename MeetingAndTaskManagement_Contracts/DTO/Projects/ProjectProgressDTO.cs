using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Projects
{
    // GET /projects/{id}/progress (FR-PRJ-06, BR-PRJ-04)
    public class ProjectProgressDTO
    {
        public int TotalTasks { get; set; }
        // Số công việc theo từng trạng thái; trạng thái không có công việc nào vẫn có mặt với giá trị 0
        public Dictionary<WorkTaskStatus, int> CountsByStatus { get; set; } = new();
        // Số công việc Done chia cho (tổng trừ số công việc Cancelled), làm tròn số nguyên; mẫu số bằng 0 thì là 0
        public int PercentComplete { get; set; }
    }
}
