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

        public Task<RefreshToken?> GetByTokenHashAsync(string tokenHash)
        {
            return _dbContext.RefreshTokens
                .Include(t => t.User)
                .FirstOrDefaultAsync(t => t.TokenHash == tokenHash);
        }

        public Task<List<RefreshToken>> GetActiveByUserIdAsync(int userId)
        {
            return _dbContext.RefreshTokens
                .Where(t => t.UserId == userId && t.RevokedAt == null)
                .ToListAsync();
        }

        public Task<List<RefreshToken>> GetActiveBySessionIdAsync(Guid sessionId)
        {
            return _dbContext.RefreshTokens
                .Where(t => t.SessionId == sessionId && t.RevokedAt == null)
                .ToListAsync();
        }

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
