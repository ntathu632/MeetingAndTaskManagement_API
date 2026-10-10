using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Meetings
{
    // PUT /meetings/{id}/attendance (FR-MTG-13, BR-MTG-11)
    public class UpdateAttendanceRequestDTO
    {
        [Required(ErrorMessage = "Vui lòng chọn người cần điểm danh")]
        [MinLength(1, ErrorMessage = "Vui lòng chọn người cần điểm danh")]
        [MaxLength(500, ErrorMessage = "Tối đa 500 người một lần điểm danh")]
        public List<AttendanceItemDTO> Items { get; set; } = new();
    }

    public class AttendanceItemDTO
    {
        public int UserId { get; set; }

        // Unknown, Present hoặc Absent
        [Required(ErrorMessage = "Vui lòng chọn trạng thái điểm danh")]
        public Attendance? Attendance { get; set; }
    }
}
