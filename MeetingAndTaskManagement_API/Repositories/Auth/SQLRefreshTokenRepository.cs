using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Auth
{
    public class SQLRefreshTokenRepository : IRefreshTokenRepository
    {
        private readonly AppDbContext _dbContext;

        public SQLRefreshTokenRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        // Tìm refresh token theo mã băm. Token gốc không lưu trong CSDL, chỉ lưu bản băm.
        public Task<RefreshToken?> GetByTokenHashAsync(string tokenHash)
        {
            return _dbContext.RefreshTokens
                .Include(t => t.User)
                .FirstOrDefaultAsync(t => t.TokenHash == tokenHash);
        }

        // Các token chưa bị thu hồi của một người, để đăng xuất khỏi mọi thiết bị.
        public Task<List<RefreshToken>> GetActiveByUserIdAsync(int userId)
        {
            return _dbContext.RefreshTokens
                .Where(t => t.UserId == userId && t.RevokedAt == null)
                .ToListAsync();
        }

        // Các token chưa bị thu hồi của một phiên đăng nhập.
        public Task<List<RefreshToken>> GetActiveBySessionIdAsync(Guid sessionId)
        {
            return _dbContext.RefreshTokens
                .Where(t => t.SessionId == sessionId && t.RevokedAt == null)
                .ToListAsync();
        }

        // Thời điểm cả phiên hết hạn (một phiên có thể xoay nhiều refresh token liên tiếp nhưng hạn của phiên giữ nguyên).
        public Task<DateTime?> GetSessionExpiresAtAsync(Guid sessionId)
        {
            return _dbContext.RefreshTokens
                .Where(t => t.SessionId == sessionId)
                .Select(t => (DateTime?)t.SessionExpiresAt)
                .FirstOrDefaultAsync();
        }

        public void Add(RefreshToken refreshToken)
        {
            _dbContext.RefreshTokens.Add(refreshToken);
        }

        public Task SaveChangesAsync()
        {
            return _dbContext.SaveChangesAsync();
        }
    }
}
