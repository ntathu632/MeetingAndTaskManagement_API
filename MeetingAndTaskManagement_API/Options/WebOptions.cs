namespace MeetingAndTaskManagement_API.Options
{
    // Địa chỉ gốc của ứng dụng web, để dựng liên kết tuyệt đối trong email (ví dụ liên kết đặt lại mật khẩu)
    public class WebOptions
    {
        public const string SectionName = "Web";

        public string BaseUrl { get; set; } = "https://localhost:7271";
    }
}
