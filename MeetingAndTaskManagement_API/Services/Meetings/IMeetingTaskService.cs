using MeetingAndTaskManagement_Contracts.DTO.Meetings;

namespace MeetingAndTaskManagement_API.Services.Meetings
{
    // Việc cần làm sau họp (FR-MIN-02, FR-MIN-08, BR-MIN-05, BR-MIN-06)
    public interface IMeetingTaskService
    {
        // Người xem được cuộc họp thì xem được danh sách này (không xem được → NOT_FOUND)
        Task<List<MeetingTaskDTO>> ListAsync(int meetingId, int userId, bool isAdmin);

        // Chủ trì hoặc thư ký, khi Đang họp: tạo công việc mới gắn với cuộc họp
        Task<MeetingTaskDTO> CreateAsync(int meetingId, int userId, bool isAdmin, CreateMeetingTaskRequestDTO request);

        // Chủ trì hoặc thư ký, khi Đang họp: liên kết công việc có sẵn mà người đó xem được. Đã liên kết rồi thì giữ nguyên
        Task<MeetingTaskDTO> LinkAsync(int meetingId, int userId, bool isAdmin, int taskId);

        // Chủ trì hoặc thư ký, khi Đang họp: bỏ liên kết (công việc vẫn còn)
        Task UnlinkAsync(int meetingId, int userId, bool isAdmin, int taskId);
    }
}
