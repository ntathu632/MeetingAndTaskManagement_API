using System.Net;

namespace MeetingAndTaskManagement_API.Services.Email
{
    public static class AccountEmailTemplates
    {
        // FR-USR-01: gửi mật khẩu tạm cho người dùng mới
        public static (string Subject, string Body) TemporaryPassword(string fullName, string email, string temporaryPassword)
        {
            var body = $"""
                <p>Xin chào {WebUtility.HtmlEncode(fullName)},</p>
                <p>Tài khoản Cadence của bạn đã được tạo.</p>
                <p>Email đăng nhập: <strong>{WebUtility.HtmlEncode(email)}</strong><br />
                Mật khẩu tạm: <strong>{WebUtility.HtmlEncode(temporaryPassword)}</strong></p>
                <p>Bạn sẽ được yêu cầu đổi mật khẩu ngay lần đăng nhập đầu tiên.</p>
                """;
            return ("Tài khoản Cadence của bạn", body);
        }

        // FR-USR-06: gửi mật khẩu tạm mới khi Admin đặt lại mật khẩu
        public static (string Subject, string Body) PasswordReset(string fullName, string email, string temporaryPassword)
        {
            var body = $"""
                <p>Xin chào {WebUtility.HtmlEncode(fullName)},</p>
                <p>Mật khẩu tài khoản Cadence của bạn đã được quản trị viên đặt lại.</p>
                <p>Email đăng nhập: <strong>{WebUtility.HtmlEncode(email)}</strong><br />
                Mật khẩu tạm: <strong>{WebUtility.HtmlEncode(temporaryPassword)}</strong></p>
                <p>Bạn sẽ được yêu cầu đổi mật khẩu ngay lần đăng nhập tiếp theo.</p>
                """;
            return ("Mật khẩu Cadence của bạn đã được đặt lại", body);
        }
    }
}
