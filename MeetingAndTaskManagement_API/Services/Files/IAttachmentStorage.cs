namespace MeetingAndTaskManagement_API.Services.Files
{
    // Lưu tệp đính kèm ngoài thư mục web công khai (BR-FILE-01); tên gốc của tệp không được dùng làm tên lưu
    public interface IAttachmentStorage
    {
        // Trả về đường dẫn tương đối {yyyy}/{MM}/{guid}.{ext} để lưu vào Attachments.StoredPath
        Task<string> SaveAsync(Stream content, string extension);

        // Trả null khi tệp không còn trên ổ đĩa
        Stream? Open(string relativePath);

        void Delete(string relativePath);
    }
}
