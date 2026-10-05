using System.Text.Json;
using System.Text.Json.Serialization;

namespace MeetingAndTaskManagement_Web.ApiClients
{
    // Problem Details do API trả về (SRS 8.1)
    public class ApiProblem
    {
        public int Status { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string? Detail { get; set; }
        public Dictionary<string, string[]> Errors { get; set; } = new();
        public string? TraceId { get; set; }

        // Dữ liệu bổ sung tùy mã lỗi, ví dụ lockoutEnd của ACCOUNT_LOCKED
        [JsonExtensionData]
        public Dictionary<string, JsonElement> Extensions { get; set; } = new();
    }
}
