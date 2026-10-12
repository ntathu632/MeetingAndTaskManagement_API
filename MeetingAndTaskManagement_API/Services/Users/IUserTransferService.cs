using MeetingAndTaskManagement_Contracts.DTO.Users;

namespace MeetingAndTaskManagement_API.Services.Users
{
    public interface IUserTransferService
    {
        Task<UserOpenItemsDTO> GetOpenItemsAsync(int userId);
        Task<TransferUserResultDTO> TransferAsync(int userId, int adminId, TransferUserRequestDTO request);
    }
}
