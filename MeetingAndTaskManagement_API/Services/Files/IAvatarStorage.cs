namespace MeetingAndTaskManagement_API.Services.Files
{
    // Lưu tệp ảnh đại diện ngoài thư mục web công khai (BR-FILE-01); tên gốc của tệp không được dùng làm tên lưu
    public interface IAvatarStorage
    {
        // Trả về đường dẫn tương đối để lưu vào AspNetUsers.AvatarPath
        Task<string> SaveAsync(Stream content, string extension);

        // Trả null khi tệp không còn trên ổ đĩa
        Stream? Open(string relativePath);

        void Delete(string relativePath);
    }
}
