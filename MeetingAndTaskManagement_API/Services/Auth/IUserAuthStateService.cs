namespace MeetingAndTaskManagement_API.Services.Auth
{
    public interface IUserAuthStateService
    {
        Task<UserAuthState?> GetAsync(int userId);
        void Invalidate(int userId);
    }
}
