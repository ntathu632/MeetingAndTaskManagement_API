using MeetingAndTaskManagement_Contracts.DTO.Users;

namespace MeetingAndTaskManagement_API.Services.Users
{
    public interface IUserImportService
    {
        Task<UserImportResultDTO> ImportAsync(Stream content, string fileName, long length);

        // Đọc và kiểm tra từng dòng như khi import thật nhưng không tạo tài khoản nào
        Task<UserImportPreviewDTO> PreviewAsync(Stream content, string fileName, long length);
    }
}
