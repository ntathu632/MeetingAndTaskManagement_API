using MeetingAndTaskManagement_API.Models.Domain;

namespace MeetingAndTaskManagement_API.Repositories.Auth
{
    public interface IRefreshTokenRepository
    {
        // Tìm token theo mã băm.
        Task<RefreshToken?> GetByTokenHashAsync(string tokenHash);
        // Token còn hiệu lực của một người.
        Task<List<RefreshToken>> GetActiveByUserIdAsync(int userId);
        // Token còn hiệu lực của một phiên đăng nhập.
        Task<List<RefreshToken>> GetActiveBySessionIdAsync(Guid sessionId);
        // Hạn của cả phiên đăng nhập.
        Task<DateTime?> GetSessionExpiresAtAsync(Guid sessionId);
        void Add(RefreshToken refreshToken);
        Task SaveChangesAsync();
    }
}
