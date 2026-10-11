using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Notifications
{
    public class SQLEmailOutboxRepository : IEmailOutboxRepository
    {
        private readonly AppDbContext _dbContext;

        public SQLEmailOutboxRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<List<EmailOutbox>> ClaimDueAsync(DateTime nowUtc, TimeSpan lease, int batchSize)
        {
            var candidateIds = await _dbContext.EmailOutbox.AsNoTracking()
                .Where(e => e.Status == EmailOutboxStatus.Pending && e.NextAttemptAt <= nowUtc)
                .OrderBy(e => e.NextAttemptAt).ThenBy(e => e.Id)
                .Select(e => e.Id)
                .Take(batchSize)
                .ToListAsync();

            var leasedUntil = nowUtc.Add(lease);
            var claimed = new List<int>();
            foreach (var id in candidateIds)
            {
                // Một câu UPDATE có điều kiện là nguyên tử: chỉ một lượt chạy thuê được email này
                var rows = await _dbContext.EmailOutbox
                    .Where(e => e.Id == id && e.Status == EmailOutboxStatus.Pending && e.NextAttemptAt <= nowUtc)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(e => e.NextAttemptAt, leasedUntil));
                if (rows == 1)
                {
                    claimed.Add(id);
                }
            }

            return await _dbContext.EmailOutbox.AsNoTracking().Where(e => claimed.Contains(e.Id)).OrderBy(e => e.Id).ToListAsync();
        }

        public Task AddAsync(EmailOutbox email)
        {
            _dbContext.EmailOutbox.Add(email);
            return _dbContext.SaveChangesAsync();
        }

        public Task UpdateAfterAttemptAsync(int id, EmailOutboxStatus status, int attempts, DateTime nextAttemptAt, string? lastError)
        {
            return _dbContext.EmailOutbox
                .Where(e => e.Id == id)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(e => e.Status, status)
                    .SetProperty(e => e.Attempts, attempts)
                    .SetProperty(e => e.NextAttemptAt, nextAttemptAt)
                    .SetProperty(e => e.LastError, lastError));
        }
    }
}
