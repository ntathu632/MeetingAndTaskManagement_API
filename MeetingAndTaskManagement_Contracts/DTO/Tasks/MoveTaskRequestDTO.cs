namespace MeetingAndTaskManagement_Contracts.DTO.Tasks
{
    // PATCH /tasks/{id}/position (FR-TSK-17)
    public class MoveTaskRequestDTO
    {
        // Thẻ đứng ngay trước trong cùng cột; bỏ trống để đưa thẻ lên đầu cột
        public int? AfterTaskId { get; set; }
    }
}
