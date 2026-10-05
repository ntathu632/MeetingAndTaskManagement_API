using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Users;

namespace MeetingAndTaskManagement_API.Services.Users
{
    public interface IUserService
    {
        Task<PagedResultDTO<UserDTO>> GetListAsync(UserQueryDTO query, bool isAdmin);
        Task<UserDTO> GetAsync(int id, bool isAdmin);
    }
}
