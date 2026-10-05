using MeetingAndTaskManagement_API.Models.Domain;

namespace MeetingAndTaskManagement_API.Services.Auth
{
    public interface ISessionRevocationService
    {
        // BR-AUTH-04: đổi security stamp và thu hồi mọi refresh token của người dùng
        Task RevokeAllAsync(AppUser user);
    }
}
