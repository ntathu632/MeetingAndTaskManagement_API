using MeetingAndTaskManagement_Contracts.DTO.Users;

namespace MeetingAndTaskManagement_API.Services.Users
{
    public record AvatarFile(Stream Content, string ContentType);

    // Hồ sơ cá nhân và ảnh đại diện (FR-AUTH-08)
    public interface IProfileService
    {
        Task<UserDTO> GetAsync(int userId);
        Task<UserDTO> UpdateAsync(int userId, UpdateProfileRequestDTO request);
        Task<UserDTO> UploadAvatarAsync(int userId, string fileName, string? contentType, Stream content);
        Task<AvatarFile> GetAvatarAsync(int userId, bool requesterIsAdmin);
    }
}
