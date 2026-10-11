namespace MeetingAndTaskManagement_API.Services.Minutes
{
    // BR-MIN-04: làm sạch HTML của biên bản trước khi lưu
    public interface IMinutesHtmlSanitizer
    {
        string Sanitize(string html);
    }
}
