namespace MeetingAndTaskManagement_Contracts.DTO.Users
{
    // POST /users/{id}/reset-password (FR-USR-06): mật khẩu tạm chỉ được trả đúng một lần
    public class TemporaryPasswordDTO
    {
        public string TemporaryPassword { get; set; } = string.Empty;

        // false khi chưa cấu hình SMTP hoặc gửi lỗi: Admin cần chuyển mật khẩu tạm cho người dùng theo cách khác
        public bool EmailSent { get; set; }
    }
}
