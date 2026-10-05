namespace MeetingAndTaskManagement_Web.Models;

// SCR-29: trang lỗi chung 403 / 404 / 500 kèm traceId
public class ErrorViewModel
{
    public int StatusCode { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public string? TraceId { get; set; }
}
