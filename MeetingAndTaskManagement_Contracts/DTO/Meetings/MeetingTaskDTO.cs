using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Meetings
{
    // Một dòng của "Việc cần làm sau họp" (GET /meetings/{id}/tasks, FR-MIN-02, 08, BR-MIN-06)
    public class MeetingTaskDTO
    {
        public int TaskId { get; set; }
        public string Title { get; set; } = string.Empty;
        public WorkTaskStatus Status { get; set; }
        public TaskPriority Priority { get; set; }
        public int AssigneeId { get; set; }
        public string AssigneeName { get; set; } = string.Empty;
        public DateOnly? DueDate { get; set; }
        public bool IsOverdue { get; set; }
        // true: công việc được tạo ngay trong cuộc họp này; false: công việc có sẵn được liên kết vào
        public bool CreatedInMeeting { get; set; }
        public DateTime LinkedAt { get; set; }
    }

    // POST /meetings/{id}/tasks (FR-MIN-02, BR-MIN-05). Không áp dụng BR-TSK-01: người được giao là người tham dự có phản hồi ≠ Declined
    public class CreateMeetingTaskRequestDTO
    {
        private string _title = string.Empty;
        private string? _description;

        [Required(ErrorMessage = "Vui lòng nhập tiêu đề công việc")]
        [StringLength(200, MinimumLength = 1, ErrorMessage = "Tiêu đề dài 1–200 ký tự")]
        public string Title
        {
            get => _title;
            set => _title = value?.Trim() ?? string.Empty;
        }

        [StringLength(4000, ErrorMessage = "Mô tả tối đa 4.000 ký tự")]
        public string? Description
        {
            get => _description;
            set => _description = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        [Required(ErrorMessage = "Vui lòng chọn người được giao")]
        public int? AssigneeId { get; set; }

        // Bỏ trống = dự án của cuộc họp (BR-MTG-19); gửi giá trị khác để đổi dự án
        public int? ProjectId { get; set; }

        public DateOnly? DueDate { get; set; }
        public TaskPriority Priority { get; set; } = TaskPriority.Medium;
    }

    // POST /meetings/{id}/linked-tasks (FR-MIN-08, BR-MIN-06)
    public class LinkTaskRequestDTO
    {
        [Required(ErrorMessage = "Vui lòng chọn công việc cần liên kết")]
        public int? TaskId { get; set; }
    }
}
