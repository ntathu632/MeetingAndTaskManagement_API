namespace MeetingAndTaskManagement_API.Services.Files
{
    // Lưu tại App_Data/uploads/{yyyy}/{MM}/{guid}.{ext} (BR-FILE-01)
    public class LocalAttachmentStorage : IAttachmentStorage
    {
        private readonly string _root;
        private readonly ILogger<LocalAttachmentStorage> _logger;

        public LocalAttachmentStorage(IWebHostEnvironment environment, ILogger<LocalAttachmentStorage> logger)
        {
            _root = Path.GetFullPath(Path.Combine(environment.ContentRootPath, "App_Data", "uploads"));
            _logger = logger;
        }

        public async Task<string> SaveAsync(Stream content, string extension)
        {
            var now = DateTime.UtcNow;
            var relativePath = $"{now:yyyy}/{now:MM}/{Guid.NewGuid():N}.{extension}";
            var fullPath = Resolve(relativePath);

            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            await using var file = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await content.CopyToAsync(file);
            return relativePath;
        }

        public Stream? Open(string relativePath)
        {
            var fullPath = Resolve(relativePath);
            return File.Exists(fullPath)
                ? new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true)
                : null;
        }

        public void Delete(string relativePath)
        {
            try
            {
                var fullPath = Resolve(relativePath);
                if (File.Exists(fullPath))
                {
                    File.Delete(fullPath);
                }
            }
            catch (IOException exception)
            {
                // Tệp mồ côi không làm hỏng nghiệp vụ chính; chỉ ghi lại để dọn sau
                _logger.LogWarning("Không xóa được tệp đính kèm: {Message}", exception.Message);
            }
        }

        // Chặn đường dẫn thoát khỏi thư mục uploads (path traversal)
        private string Resolve(string relativePath)
        {
            var fullPath = Path.GetFullPath(Path.Combine(_root, relativePath));
            if (!fullPath.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Đường dẫn tệp nằm ngoài thư mục uploads");
            }
            return fullPath;
        }
    }
}
