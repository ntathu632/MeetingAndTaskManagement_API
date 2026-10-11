using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Contracts.DTO.Tasks
{
    // POST /tasks/{id}/watchers (FR-TSK-12): UserId là chính mình thì tự theo dõi, là người khác thì thêm người theo dõi
    public class AddTaskWatcherRequestDTO
    {
        [Required(ErrorMessage = "Vui lòng chọn người theo dõi")]
        public int? UserId { get; set; }
    }
}
