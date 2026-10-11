namespace MeetingAndTaskManagement_Contracts.DTO.Meetings
{
    // POST /meetings/{id}/participants (FR-MTG-02, 09, 22)
    public class AddMeetingParticipantsRequestDTO
    {
        public List<int> UserIds { get; set; } = new();

        // Mời cả phòng ban: thêm thành viên đang hoạt động trực tiếp của phòng ban (BR-MTG-08)
        public List<int> DepartmentIds { get; set; } = new();

        // Người tham dự khác (mời thêm) chỉ được để false (BR-MTG-17)
        public bool IsRequired { get; set; }

        // true → thêm dù có cảnh báo mềm (PARTICIPANT_BUSY, CAPACITY_EXCEEDED). BR-MTG-04
        public bool IgnoreWarnings { get; set; }
    }
}
