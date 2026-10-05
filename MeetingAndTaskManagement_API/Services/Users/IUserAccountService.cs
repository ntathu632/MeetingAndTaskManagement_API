using MeetingAndTaskManagement_Contracts.DTO.Users;

namespace MeetingAndTaskManagement_API.Services.Users
{
    // Admin quản lý tài khoản (FR-USR-01, 02, 03, 04, 06)
    public interface IUserAccountService
    {
        Task<UserCreatedDTO> CreateAsync(CreateUserRequestDTO request);
        Task<UserDTO> UpdateAsync(int id, SaveUserRequestDTO request);
        Task DeactivateAsync(int id, int currentUserId);
        Task ActivateAsync(int id);
        Task AnonymizeAsync(int id, int currentUserId);
        Task<UserDTO> ChangeRoleAsync(int id, ChangeRoleRequestDTO request);
        Task<TemporaryPasswordDTO> ResetPasswordAsync(int id);
    }
}
