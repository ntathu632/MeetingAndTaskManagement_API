using MeetingAndTaskManagement_API.Models.Domain;

namespace MeetingAndTaskManagement_API.Repositories.Auth
{
    public interface IRefreshTokenRepository
    {
        Task<RefreshToken?> GetByTokenHashAsync(string tokenHash);
        Task<List<RefreshToken>> GetActiveByUserIdAsync(int userId);
        Task<List<RefreshToken>> GetActiveBySessionIdAsync(Guid sessionId);
        Task<DateTime?> GetSessionExpiresAtAsync(Guid sessionId);
        void Add(RefreshToken refreshToken);
        Task SaveChangesAsync();
    }
}
