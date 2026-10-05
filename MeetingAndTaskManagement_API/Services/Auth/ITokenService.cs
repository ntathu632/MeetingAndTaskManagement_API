using MeetingAndTaskManagement_API.Models.Domain;

namespace MeetingAndTaskManagement_API.Services.Auth
{
    public interface ITokenService
    {
        (string Token, DateTime ExpiresAt) CreateAccessToken(AppUser user, string role, Guid sessionId, DateTime now);
        string GenerateRefreshToken();
        string HashRefreshToken(string refreshToken);
    }
}
