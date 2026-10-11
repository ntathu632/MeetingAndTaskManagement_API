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
                <p>Tài khoản MeetSpace của bạn đã được tạo.</p>
                <p>Email đăng nhập: <strong>{WebUtility.HtmlEncode(email)}</strong><br />
                Mật khẩu tạm: <strong>{WebUtility.HtmlEncode(temporaryPassword)}</strong></p>
                <p>Bạn sẽ được yêu cầu đổi mật khẩu ngay lần đăng nhập đầu tiên.</p>
                """;
            return ("Tài khoản MeetSpace của bạn", body);
        }

        // FR-USR-06: gửi mật khẩu tạm mới khi Admin đặt lại mật khẩu
        public static (string Subject, string Body) PasswordReset(string fullName, string email, string temporaryPassword)
        {
            var body = $"""
                <p>Xin chào {WebUtility.HtmlEncode(fullName)},</p>
                <p>Mật khẩu tài khoản MeetSpace của bạn đã được quản trị viên đặt lại.</p>
                <p>Email đăng nhập: <strong>{WebUtility.HtmlEncode(email)}</strong><br />
                Mật khẩu tạm: <strong>{WebUtility.HtmlEncode(temporaryPassword)}</strong></p>
                <p>Bạn sẽ được yêu cầu đổi mật khẩu ngay lần đăng nhập tiếp theo.</p>
                """;
            return ("Mật khẩu MeetSpace của bạn đã được đặt lại", body);
        }

        // FR-AUTH-04: liên kết đặt lại mật khẩu, hiệu lực trong thời gian ngắn và chỉ dùng được một lần
        public static (string Subject, string Body) PasswordResetLink(string fullName, string resetLink, int validMinutes)
        {
            var body = $"""
                <p>Xin chào {WebUtility.HtmlEncode(fullName)},</p>
                <p>Chúng tôi nhận được yêu cầu đặt lại mật khẩu tài khoản MeetSpace của bạn. Bấm vào liên kết dưới đây để đặt mật khẩu mới:</p>
                <p><a href="{WebUtility.HtmlEncode(resetLink)}">Đặt lại mật khẩu</a></p>
                <p>Liên kết có hiệu lực trong {validMinutes} phút và chỉ dùng được một lần. Nếu bạn không yêu cầu, hãy bỏ qua email này, mật khẩu của bạn vẫn giữ nguyên.</p>
                """;
            return ("Đặt lại mật khẩu MeetSpace", body);
        }
    }
}
