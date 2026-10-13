using MeetingAndTaskManagement_API.Models.Domain;

namespace MeetingAndTaskManagement_API.Repositories.Users
{
    public interface IUserTransferRepository
    {
        // Người dùng cần bàn giao việc (nghỉ việc, khóa tài khoản)
        Task<AppUser?> GetUserAsync(int id);
        // Công việc chưa Hoàn thành, chưa Hủy mà người dùng là người được giao hoặc người giao; kèm dự án và thành viên; có theo dõi thay đổi
        Task<List<WorkTask>> GetOpenTasksAsync(int userId);
        // Cuộc họp Nháp, Đã lên lịch do người dùng tổ chức; kèm người tham dự; có theo dõi thay đổi
        Task<List<Meeting>> GetOpenMeetingsAsync(int userId);
        // Dự án chưa lưu trữ mà người dùng là trưởng dự án đang hoạt động duy nhất; kèm thành viên; có theo dõi thay đổi
        Task<List<Project>> GetSoleLeadProjectsAsync(int userId);
        // Ghi lịch sử công việc khi bàn giao sang người khác
        void AddTaskHistory(TaskHistory history);
        Task SaveChangesAsync();
    }
}
