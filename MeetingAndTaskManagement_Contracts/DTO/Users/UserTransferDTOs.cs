using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Users
{
    // GET /users/{id}/open-items (FR-USR-03, FR-USR-07): những gì người dùng còn nắm giữ, cần xử lý trước khi vô hiệu hóa
    public class UserOpenItemsDTO
    {
        // Công việc chưa Hoàn thành, chưa Hủy mà người dùng là người được giao hoặc người giao
        public List<OpenTaskItemDTO> Tasks { get; set; } = new();
        // Cuộc họp Nháp, Đã lên lịch do người dùng tổ chức
        public List<OpenMeetingItemDTO> Meetings { get; set; } = new();
        // Dự án chưa lưu trữ mà người dùng là trưởng dự án đang hoạt động duy nhất
        public List<OpenProjectItemDTO> Projects { get; set; } = new();
    }

    public class OpenTaskItemDTO
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public WorkTaskStatus Status { get; set; }
        public string? ProjectName { get; set; }
        public DateOnly? DueDate { get; set; }
        // Người dùng là người được giao
        public bool IsAssignee { get; set; }
        // Người dùng là người giao
        public bool IsAssigner { get; set; }
    }

    public class OpenMeetingItemDTO
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public DateTime StartTime { get; set; }
        public MeetingStatus Status { get; set; }
    }

    public class OpenProjectItemDTO
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    // Cách xử lý cuộc họp còn lại của người bị chuyển giao (FR-USR-07 b)
    public enum MeetingTransferAction
    {
        // Người nhận trở thành người tổ chức
        Transfer,
        // Hủy cuộc họp Đã lên lịch (kèm lý do, báo người tham dự) và xóa cuộc họp Nháp
        Cancel
    }

    // POST /users/{id}/transfer (FR-USR-07)
    public class TransferUserRequestDTO
    {
        private string? _cancelReason;

        [Required(ErrorMessage = "Vui lòng chọn người nhận")]
        public int? ToUserId { get; set; }

        public MeetingTransferAction MeetingAction { get; set; } = MeetingTransferAction.Transfer;

        // Bắt buộc khi MeetingAction = Cancel và có cuộc họp Đã lên lịch (BR-GEN-04: 1–500 ký tự)
        [StringLength(500, ErrorMessage = "Lý do hủy tối đa 500 ký tự")]
        public string? CancelReason
        {
            get => _cancelReason;
            set => _cancelReason = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }

    public class TransferUserResultDTO
    {
        public int TasksTransferred { get; set; }
        public int MeetingsTransferred { get; set; }
        public int MeetingsCancelled { get; set; }
        // Cuộc họp Nháp bị xóa
        public int DraftsDeleted { get; set; }
        public int ProjectsTransferred { get; set; }
    }
}
