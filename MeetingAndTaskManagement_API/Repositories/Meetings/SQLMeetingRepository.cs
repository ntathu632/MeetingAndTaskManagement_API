using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Meetings
{
    public class SQLMeetingRepository : IMeetingRepository
    {
        // BR-MTG-02: Nháp và Đã hủy không giữ phòng
        private static readonly MeetingStatus[] RoomHoldingStatuses =
        {
            MeetingStatus.Scheduled, MeetingStatus.InProgress, MeetingStatus.Closed
        };

        private readonly AppDbContext _dbContext;

        public SQLMeetingRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<(List<MeetingListRow> Items, int TotalItems)> SearchAsync(MeetingSearchCriteria criteria)
        {
            var userId = criteria.UserId;
            var nowUtc = DateTime.UtcNow;
            var query = _dbContext.Meetings.AsNoTracking();

            // Chỉ trả cuộc họp người dùng xem được (3B.1); Nháp chỉ người tổ chức, chủ trì, thư ký thấy
            query = criteria.Scope switch
            {
                // Sắp tới: đang họp, hoặc đã lên lịch và chưa quá giờ kết thúc; cuộc họp đã lên lịch nhưng qua giờ mà chưa ai bắt đầu thuộc tab Đã qua
                MeetingListScope.Upcoming => query.Where(m =>
                    (m.Status == MeetingStatus.InProgress || (m.Status == MeetingStatus.Scheduled && m.EndTime > nowUtc))
                    && (m.OrganizerId == userId || m.ChairId == userId || m.SecretaryId == userId
                        || m.Participants.Any(p => p.UserId == userId))),
                MeetingListScope.Past => query.Where(m =>
                    (m.Status == MeetingStatus.Closed || m.Status == MeetingStatus.Cancelled
                        || (m.Status == MeetingStatus.Scheduled && m.EndTime <= nowUtc))
                    && (m.OrganizerId == userId || m.ChairId == userId || m.SecretaryId == userId
                        || m.Participants.Any(p => p.UserId == userId))),
                MeetingListScope.Organized => query.Where(m =>
                    m.OrganizerId == userId && m.Status != MeetingStatus.Draft),
                MeetingListScope.Invited => query.Where(m =>
                    m.OrganizerId != userId
                    && (m.Status == MeetingStatus.Scheduled || m.Status == MeetingStatus.InProgress)
                    && m.Participants.Any(p => p.UserId == userId
                        && (p.Response == ParticipantResponse.Pending || p.Response == ParticipantResponse.Tentative))),
                MeetingListScope.Accepted => query.Where(m =>
                    (m.Status == MeetingStatus.InProgress || (m.Status == MeetingStatus.Scheduled && m.EndTime > nowUtc))
                    && m.Participants.Any(p => p.UserId == userId && p.Response == ParticipantResponse.Accepted)),
                MeetingListScope.Declined => query.Where(m =>
                    m.Status != MeetingStatus.Draft
                    && m.Participants.Any(p => p.UserId == userId && p.Response == ParticipantResponse.Declined)),
                MeetingListScope.Drafts => query.Where(m =>
                    m.Status == MeetingStatus.Draft
                    && (m.OrganizerId == userId || m.ChairId == userId || m.SecretaryId == userId)),
                _ => query
            };

            // Lọc theo dự án: người liên quan thấy cuộc họp của mình; thành viên dự án thấy cuộc họp không phải Nháp và không Riêng tư (BR-MTG-19)
            if (criteria.ProjectId is int projectId)
            {
                query = _dbContext.Meetings.AsNoTracking().Where(m => m.ProjectId == projectId
                    && (m.OrganizerId == userId || m.ChairId == userId || m.SecretaryId == userId
                        || (m.Status != MeetingStatus.Draft
                            && (m.Participants.Any(p => p.UserId == userId)
                                || (!m.IsPrivate && _dbContext.ProjectMembers.Any(pm => pm.ProjectId == projectId && pm.UserId == userId))))));
            }

            query = query.Where(m => m.IsRoomBooking == criteria.IsRoomBooking);

            if (criteria.From != null)
            {
                query = query.Where(m => m.StartTime >= criteria.From);
            }
            if (criteria.To != null)
            {
                query = query.Where(m => m.StartTime < criteria.To);
            }
            if (criteria.Status != null)
            {
                query = query.Where(m => m.Status == criteria.Status);
            }
            if (!string.IsNullOrWhiteSpace(criteria.Keyword))
            {
                var keyword = criteria.Keyword.Trim();
                query = query.Where(m => m.Title.Contains(keyword) || (m.Description != null && m.Description.Contains(keyword)));
            }

            var totalItems = await query.CountAsync();

            var ordered = (criteria.SortBy, criteria.Descending) switch
            {
                (MeetingSortField.Title, true) => query.OrderByDescending(m => m.Title),
                (MeetingSortField.Title, false) => query.OrderBy(m => m.Title),
                (_, true) => query.OrderByDescending(m => m.StartTime),
                _ => query.OrderBy(m => m.StartTime)
            };

            var items = await ordered
                .ThenBy(m => m.Id)
                .Skip((criteria.Page - 1) * criteria.PageSize)
                .Take(criteria.PageSize)
                .Select(m => new MeetingListRow(
                    m.Id,
                    m.Title,
                    m.StartTime,
                    m.EndTime,
                    m.Type,
                    m.RoomId,
                    m.Room == null ? null : m.Room.Name,
                    m.Status,
                    m.IsPrivate,
                    m.SeriesId,
                    m.Organizer,
                    m.Participants.Count,
                    m.Participants.Where(p => p.UserId == userId).Select(p => (ParticipantResponse?)p.Response).FirstOrDefault(), m.IsRoomBooking, m.ExpectedAttendees))
                .ToListAsync();

            return (items, totalItems);
        }

        public Task<Meeting?> GetByIdAsync(int id)
        {
            return _dbContext.Meetings.AsNoTracking()
                .Include(m => m.Room)
                .Include(m => m.Organizer)
                .Include(m => m.Chair)
                .Include(m => m.Secretary)
                .Include(m => m.Project)
                .Include(m => m.Participants).ThenInclude(p => p.User)
                .Include(m => m.AgendaItems).ThenInclude(a => a.Presenter)
                .AsSplitQuery()
                .FirstOrDefaultAsync(m => m.Id == id);
        }

        public Task<Meeting?> GetTrackedByIdAsync(int id)
        {
            return _dbContext.Meetings
                .Include(m => m.Participants)
                .Include(m => m.AgendaItems)
                .FirstOrDefaultAsync(m => m.Id == id);
        }

        public Task<Room?> GetRoomAsync(int roomId)
        {
            return _dbContext.Rooms.AsNoTracking().Include(r => r.RoomEquipments).ThenInclude(re => re.Equipment)
                .FirstOrDefaultAsync(r => r.Id == roomId);
        }

        public Task<Project?> GetProjectAsync(int projectId)
        {
            return _dbContext.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId);
        }

        public Task<bool> IsProjectMemberAsync(int projectId, int userId)
        {
            return _dbContext.ProjectMembers.AnyAsync(pm => pm.ProjectId == projectId && pm.UserId == userId);
        }

        public Task<List<AppUser>> GetUsersByIdsAsync(IReadOnlyCollection<int> ids)
        {
            return _dbContext.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToListAsync();
        }

        public Task<List<int>> GetExistingDepartmentIdsAsync(IReadOnlyCollection<int> ids)
        {
            return _dbContext.Departments.AsNoTracking().Where(d => ids.Contains(d.Id)).Select(d => d.Id).ToListAsync();
        }

        public Task<List<int>> GetActiveDepartmentMemberIdsAsync(IReadOnlyCollection<int> departmentIds)
        {
            return _dbContext.Users.AsNoTracking()
                .Where(u => u.IsActive && u.DepartmentId != null && departmentIds.Contains(u.DepartmentId.Value))
                .Select(u => u.Id)
                .ToListAsync();
        }

        public Task<bool> HasRoomConflictAsync(int roomId, DateTime start, DateTime end, int? excludeMeetingId = null)
        {
            return _dbContext.Meetings.AsNoTracking().AnyAsync(m =>
                m.RoomId == roomId
                && (excludeMeetingId == null || m.Id != excludeMeetingId)
                && RoomHoldingStatuses.Contains(m.Status)
                && m.StartTime < end
                && start < m.EndTime);
        }

        public Task<bool> HasRoomConflictAsync(int roomId, DateTime start, DateTime end, IReadOnlyCollection<int> excludeMeetingIds)
        {
            return _dbContext.Meetings.AsNoTracking().AnyAsync(m =>
                m.RoomId == roomId
                && !excludeMeetingIds.Contains(m.Id)
                && RoomHoldingStatuses.Contains(m.Status)
                && m.StartTime < end
                && start < m.EndTime);
        }

        public Task<List<Meeting>> GetTrackedSeriesMeetingsAsync(int seriesId)
        {
            return _dbContext.Meetings
                .Include(m => m.Series)
                .Include(m => m.Room)
                .Include(m => m.Participants)
                .Include(m => m.AgendaItems)
                .Where(m => m.SeriesId == seriesId)
                .OrderBy(m => m.StartTime)
                .ToListAsync();
        }

        public Task<Meeting?> GetActiveHoldAsync(int organizerId, DateTime nowUtc)
        {
            return _dbContext.Meetings.AsNoTracking()
                .Include(m => m.Room)
                .Where(m => m.OrganizerId == organizerId && m.IsRoomBooking && m.HoldExpiresAt != null && m.HoldExpiresAt > nowUtc
                    && m.Status == MeetingStatus.Scheduled)
                .OrderBy(m => m.HoldExpiresAt)
                .FirstOrDefaultAsync();
        }

        public Task<List<Meeting>> GetStartRemindersAsync(int userId, DateTime fromUtc, DateTime toUtc)
        {
            return _dbContext.Meetings.AsNoTracking()
                .Include(m => m.Room)
                .Where(m => !m.IsRoomBooking && m.Status == MeetingStatus.Scheduled
                    && (m.OrganizerId == userId || m.ChairId == userId || m.SecretaryId == userId
                        || m.Participants.Any(p => p.UserId == userId && p.Response != ParticipantResponse.Declined))
                    && m.StartTime >= fromUtc && m.StartTime <= toUtc)
                .OrderBy(m => m.StartTime)
                .ToListAsync();
        }

        public Task<List<Meeting>> GetNoShowMeetingsAsync(DateTime startedBeforeUtc, DateTime notBeforeUtc)
        {
            return _dbContext.Meetings
                .Include(m => m.Participants)
                .Where(m => !m.IsRoomBooking && m.Status == MeetingStatus.Scheduled
                    && m.StartTime <= startedBeforeUtc && m.StartTime >= notBeforeUtc)
                .ToListAsync();
        }

        // Cuộc họp đang họp đã qua giờ kết thúc; bỏ qua cuộc họp từng được mở lại (người tổ chức cố ý họp tiếp)
        public Task<List<Meeting>> GetOverdueInProgressMeetingsAsync(DateTime endedBeforeUtc)
        {
            return _dbContext.Meetings
                .Include(m => m.Participants)
                .Where(m => !m.IsRoomBooking && m.Status == MeetingStatus.InProgress && m.EndTime <= endedBeforeUtc
                    && !_dbContext.ActivityLogs.Any(a => a.EntityType == "Meeting" && a.EntityId == m.Id && a.Action == ActivityActions.MeetingReopened))
                .ToListAsync();
        }

        public Task<int> ReleaseExpiredHoldsAsync(DateTime nowUtc)
        {
            return _dbContext.Meetings
                .Where(m => m.IsRoomBooking && m.HoldExpiresAt != null && m.HoldExpiresAt <= nowUtc && m.Status == MeetingStatus.Scheduled)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(m => m.Status, MeetingStatus.Cancelled)
                    .SetProperty(m => m.CancelReason, "Hết thời gian giữ phòng")
                    .SetProperty(m => m.CancelledAt, nowUtc));
        }

        public async Task<List<BusyParticipant>> FindBusyParticipantsAsync(IReadOnlyCollection<int> userIds, DateTime start, DateTime end, int? excludeMeetingId, bool includePending = false)
        {
            if (userIds.Count == 0)
            {
                return new List<BusyParticipant>();
            }

            var conflicts = await _dbContext.MeetingParticipants.AsNoTracking()
                .Where(p => userIds.Contains(p.UserId)
                    && !p.Meeting.IsRoomBooking
                    && (p.Response == ParticipantResponse.Accepted || (includePending && p.Response != ParticipantResponse.Declined))
                    && (excludeMeetingId == null || p.MeetingId != excludeMeetingId)
                    && (p.Meeting.Status == MeetingStatus.Scheduled || p.Meeting.Status == MeetingStatus.InProgress)
                    && p.Meeting.StartTime < end
                    && start < p.Meeting.EndTime)
                .Select(p => new { p.UserId, p.Meeting.StartTime, p.Meeting.EndTime })
                .ToListAsync();

            return conflicts
                .GroupBy(c => c.UserId)
                .Select(g => g.OrderBy(c => c.StartTime).First())
                .Select(c => new BusyParticipant(c.UserId, c.StartTime, c.EndTime))
                .OrderBy(b => b.UserId)
                .ToList();
        }

        public Task<List<Room>> FindAvailableRoomsAsync(DateTime start, DateTime end, int minCapacity, int limit)
        {
            return _dbContext.Rooms.AsNoTracking()
                .Where(r => r.IsActive
                    && r.Capacity >= minCapacity
                    && !_dbContext.Meetings.Any(m =>
                        m.RoomId == r.Id
                        && RoomHoldingStatuses.Contains(m.Status)
                        && m.StartTime < end
                        && start < m.EndTime))
                .OrderBy(r => r.Capacity).ThenBy(r => r.Name)
                .Take(limit)
                .ToListAsync();
        }

        public async Task<T> RunWithRoomLockAsync<T>(int? roomId, Func<Task<T>> action)
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync();
            // Serialize schedule writes, including RSVP across different rooms and online meetings.
            await _dbContext.Database.ExecuteSqlRawAsync("DECLARE @result int; EXEC @result = sys.sp_getapplock @Resource = N'MeetSpace:MeetingSchedule', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000; IF @result < 0 THROW 51000, 'Unable to lock meeting schedule', 1;");
            if (roomId != null)
            {
                await _dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM Rooms WITH (UPDLOCK, ROWLOCK) WHERE Id = {roomId.Value}");
            }
            var result = await action();
            await transaction.CommitAsync();
            return result;
        }

        public void Add(Meeting meeting)
        {
            _dbContext.Meetings.Add(meeting);
        }

        public void Remove(Meeting meeting)
        {
            _dbContext.MeetingParticipants.RemoveRange(meeting.Participants);
            _dbContext.MeetingAgendaItems.RemoveRange(meeting.AgendaItems);
            _dbContext.Meetings.Remove(meeting);
        }

        public void RemoveAgendaItem(MeetingAgendaItem item)
        {
            _dbContext.MeetingAgendaItems.Remove(item);
        }

        public void RemoveParticipant(MeetingParticipant participant)
        {
            _dbContext.MeetingParticipants.Remove(participant);
        }

        public async Task SaveChangesAsync()
        {
            try
            {
                await _dbContext.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConcurrencyConflictException();
            }
        }
    }
}
