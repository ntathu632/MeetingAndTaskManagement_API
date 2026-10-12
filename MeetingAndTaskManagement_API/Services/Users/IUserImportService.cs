using MeetingAndTaskManagement_Contracts.DTO.Users;

namespace MeetingAndTaskManagement_API.Services.Users
{
    public interface IUserImportService
    {
        Task<UserImportResultDTO> ImportAsync(Stream content, string fileName, long length);
    }
}
