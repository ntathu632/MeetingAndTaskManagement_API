namespace MeetingAndTaskManagement_Contracts.DTO.Users
{
    // FR-USR-01: mật khẩu tạm chỉ được trả đúng một lần, lúc tạo tài khoản
    public class UserCreatedDTO
    {
        public UserDTO User { get; set; } = new();
        public string TemporaryPassword { get; set; } = string.Empty;

        // false khi chưa cấu hình SMTP hoặc gửi lỗi: Admin cần chuyển mật khẩu tạm cho người dùng theo cách khác
        public bool EmailSent { get; set; }
    }
}
