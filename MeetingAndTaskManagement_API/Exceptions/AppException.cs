namespace MeetingAndTaskManagement_API.Exceptions
{
    // Lỗi nghiệp vụ do Service ném ra, được AppExceptionHandler chuyển thành Problem Details
    public class AppException : Exception
    {
        public AppException(string code, string? detail = null, IDictionary<string, object?>? extensions = null)
            : base(detail ?? code)
        {
            var (statusCode, title) = ErrorDefinitions.Get(code);
            Code = code;
            StatusCode = statusCode;
            Title = title;
            Detail = detail;
            Extensions = extensions ?? new Dictionary<string, object?>();
        }

        public string Code { get; }
        public int StatusCode { get; }
        public string Title { get; }
        public string? Detail { get; }
        public IDictionary<string, object?> Extensions { get; }
    }
}
