using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Services.Files;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Identity;

namespace MeetingAndTaskManagement_API.Services.Users
{
    public class ProfileService : IProfileService
    {
        private readonly UserManager<AppUser> _userManager;
        private readonly IUserService _userService;
        private readonly IAvatarStorage _avatarStorage;

        public ProfileService(UserManager<AppUser> userManager, IUserService userService, IAvatarStorage avatarStorage)
        {
            _userManager = userManager;
            _userService = userService;
            _avatarStorage = avatarStorage;
        }

        // Người dùng xem hồ sơ của chính mình nên thấy đủ các trường (như Admin xem)
        public Task<UserDTO> GetAsync(int userId)
        {
            return _userService.GetAsync(userId, isAdmin: true);
        }

        public async Task<UserDTO> UpdateAsync(int userId, UpdateProfileRequestDTO request)
        {
            var user = await FindAsync(userId);

            user.FullName = request.FullName;
            user.PhoneNumber = request.PhoneNumber;
            user.Position = request.Position;
            ThrowIfFailed(await _userManager.UpdateAsync(user));

            return await GetAsync(userId);
        }

        // BR-FILE-02: ảnh mới thay ảnh cũ, tệp cũ bị xóa khỏi ổ đĩa
        public async Task<UserDTO> UploadAvatarAsync(int userId, string fileName, string? contentType, Stream content)
        {
            var user = await FindAsync(userId);

            var buffer = await ReadAtMostAsync(content, AvatarFileRules.MaxBytes);

            var head = new byte[Math.Min(AvatarFileRules.HeadLength, (int)buffer.Length)];
            buffer.Position = 0;
            _ = await buffer.ReadAsync(head);
            var extension = AvatarFileRules.Validate(fileName, contentType, buffer.Length, head);

            buffer.Position = 0;
            var newPath = await _avatarStorage.SaveAsync(buffer, extension);
            var oldPath = user.AvatarPath;

            user.AvatarPath = newPath;
            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                _avatarStorage.Delete(newPath);
                ThrowIfFailed(result);
            }

            if (!string.IsNullOrEmpty(oldPath))
            {
                _avatarStorage.Delete(oldPath);
            }
            return await GetAsync(userId);
        }

        // Không xem được thì 404 (SRS 3): người đã vô hiệu chỉ Admin xem được
        public async Task<AvatarFile> GetAvatarAsync(int userId, bool requesterIsAdmin)
        {
            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user == null || string.IsNullOrEmpty(user.AvatarPath) || (!requesterIsAdmin && !user.IsActive))
            {
                throw new AppException(ErrorCodes.NotFound);
            }

            var stream = _avatarStorage.Open(user.AvatarPath) ?? throw new AppException(ErrorCodes.NotFound);
            return new AvatarFile(stream, AvatarFileRules.ContentTypeOf(user.AvatarPath));
        }

        // Đọc dung lượng thật của luồng (không tin Content-Length do client khai) và dừng ngay khi vượt giới hạn
        private static async Task<MemoryStream> ReadAtMostAsync(Stream content, long maxBytes)
        {
            var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await content.ReadAsync(chunk)) > 0)
            {
                if (buffer.Length + read > maxBytes)
                {
                    throw new AppException(ErrorCodes.FileTooLarge);
                }
                buffer.Write(chunk, 0, read);
            }
            return buffer;
        }

        private async Task<AppUser> FindAsync(int userId)
        {
            var user = await _userManager.FindByIdAsync(userId.ToString());
            return user == null || user.IsAnonymized ? throw new AppException(ErrorCodes.Unauthorized) : user;
        }

        private static void ThrowIfFailed(IdentityResult result)
        {
            if (!result.Succeeded)
            {
                throw new AppException(ErrorCodes.ValidationError, string.Join("; ", result.Errors.Select(e => e.Description)));
            }
        }
    }
}
