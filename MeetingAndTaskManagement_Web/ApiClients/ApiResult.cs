namespace MeetingAndTaskManagement_Web.ApiClients
{
    // Dữ liệu đọc từ API kèm ETag (null khi API không trả ETag)
    public record ApiResult<T>(T Value, string? ETag);
}
