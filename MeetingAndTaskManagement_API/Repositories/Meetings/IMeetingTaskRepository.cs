using MeetingAndTaskManagement_API.Models.Domain;

namespace MeetingAndTaskManagement_API.Repositories.Meetings
{
    public interface IMeetingTaskRepository
    {
        // Kèm công việc và người được giao; theo thời điểm liên kết. Công việc đã xóa mềm không có trong kết quả
        Task<List<MeetingTask>> ListAsync(int meetingId);
        // Bản ghi liên kết giữa cuộc họp và công việc, có theo dõi thay đổi để xóa liên kết
        Task<MeetingTask?> FindLinkAsync(int meetingId, int taskId);
        // Lấy người dùng để kiểm tra người được giao việc có tồn tại và còn hoạt động
        Task<AppUser?> GetUserAsync(int userId);
        // Lấy dự án khi tạo việc từ cuộc họp có chọn dự án
        Task<Project?> GetProjectAsync(int projectId);
        // Người được giao phải là thành viên dự án thì mới giao việc trong dự án đó
        Task<bool> IsProjectMemberAsync(int projectId, int userId);
        // Công việc mới tạo ngay từ biên bản/cuộc họp
        void AddTask(WorkTask task);
        // Gắn công việc có sẵn vào cuộc họp
        void AddLink(MeetingTask link);
        // Gỡ liên kết, không xóa công việc
        void RemoveLink(MeetingTask link);
        Task SaveChangesAsync();
    }
}
