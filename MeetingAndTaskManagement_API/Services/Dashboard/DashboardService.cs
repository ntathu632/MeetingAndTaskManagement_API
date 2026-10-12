using MeetingAndTaskManagement_API.Repositories.Dashboard;
using MeetingAndTaskManagement_Contracts.DTO.Dashboard;

namespace MeetingAndTaskManagement_API.Services.Dashboard
{
    public interface IDashboardService
    {
        Task<DashboardDTO> GetAsync(int userId);
    }

    public class DashboardService : IDashboardService
    {
        // BR-GEN-01: ngày tính theo giờ Việt Nam (UTC+7)
        private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
        private const int WorkStartHour = 8;
        private const int WorkEndHour = 17;
        private const int FeaturedCount = 4;
        private const int PopularityDays = 30;

        private readonly IDashboardRepository _repository;
        private readonly TimeProvider _timeProvider;

        public DashboardService(IDashboardRepository repository, TimeProvider timeProvider)
        {
            _repository = repository;
            _timeProvider = timeProvider;
        }

        public async Task<DashboardDTO> GetAsync(int userId)
        {
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var todayStart = DateTime.SpecifyKind((now + VietnamOffset).Date - VietnamOffset, DateTimeKind.Utc);
            var tomorrowStart = todayStart.AddDays(1);
            var yesterdayStart = todayStart.AddDays(-1);

            var rooms = await _repository.GetActiveRoomsAsync();
            var activeIds = rooms.Select(r => r.Id).ToHashSet();
            var bookings = (await _repository.GetRoomBookingsAsync(todayStart.AddDays(-PopularityDays), tomorrowStart))
                .Where(b => activeIds.Contains(b.RoomId)).ToList();
            var mine = await _repository.GetMyMeetingsAsync(userId, todayStart, tomorrowStart);

            var busyNow = bookings.Where(b => b.Start <= now && now < b.End).Select(b => b.RoomId).ToHashSet();
            var utilizationToday = Utilization(bookings, rooms.Count, todayStart);
            var utilizationYesterday = Utilization(bookings, rooms.Count, yesterdayStart);

            // Phòng nổi bật: được đặt nhiều nhất trong 30 ngày qua, cùng số lần thì xếp theo tên
            var popularity = bookings.GroupBy(b => b.RoomId).ToDictionary(g => g.Key, g => g.Count());
            var featured = rooms
                .OrderByDescending(r => popularity.GetValueOrDefault(r.Id))
                .ThenBy(r => r.Name)
                .Take(FeaturedCount)
                .Select(r => new DashboardRoomDTO
                {
                    Id = r.Id,
                    Name = r.Name,
                    Capacity = r.Capacity,
                    ImageFile = r.ImageFile,
                    IsBusyNow = busyNow.Contains(r.Id),
                    MinutesUntilFree = bookings.Where(b => b.RoomId == r.Id && b.Start <= now && now < b.End)
                        .Select(b => (int?)Math.Ceiling((b.End - now).TotalMinutes)).FirstOrDefault(),
                    Bookings = bookings.Where(b => b.RoomId == r.Id && b.Start < tomorrowStart && todayStart < b.End)
                        .OrderBy(b => b.Start)
                        .Select(b => new DashboardSlotDTO { StartTime = b.Start, EndTime = b.End })
                        .ToList(),
                    Equipment = r.Equipment
                })
                .ToList();

            return new DashboardDTO
            {
                TotalRooms = rooms.Count,
                AvailableRooms = rooms.Count(r => !busyNow.Contains(r.Id)),
                MyMeetingsToday = mine.Count,
                UtilizationPercent = utilizationToday,
                UtilizationDelta = utilizationToday - utilizationYesterday,
                TodaySchedule = mine.Select(m => new DashboardMeetingDTO
                {
                    Id = m.Id,
                    Title = m.Title,
                    StartTime = m.Start,
                    EndTime = m.End,
                    RoomName = m.RoomName,
                    Context = m.ProjectName ?? m.OrganizerDepartment
                }).ToList(),
                FeaturedRooms = featured,
                RoomTimelines = rooms.Select(r => new DashboardRoomTimelineDTO
                {
                    Id = r.Id,
                    Name = r.Name,
                    Bookings = bookings.Where(b => b.RoomId == r.Id && b.Start < tomorrowStart && todayStart < b.End)
                        .OrderBy(b => b.Start)
                        .Select(b => new DashboardSlotDTO { StartTime = b.Start, EndTime = b.End })
                        .ToList()
                }).ToList(),
                EquipmentOptions = (await _repository.GetActiveEquipmentAsync()).Select(e => new DashboardOptionDTO { Id = e.Id, Name = e.Name }).ToList(),
                Locations = rooms.Select(r => r.Location).Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l!).Distinct().OrderBy(l => l).ToList()
            };
        }

        // Tổng giờ giao với khung làm việc của ngày (theo giờ Việt Nam) chia tổng giờ làm việc của mọi phòng, làm tròn phần trăm.
        // Cuộc họp trùng nhau trong cùng phòng không xảy ra nên không cần gộp khoảng
        private static int Utilization(IEnumerable<RoomBookingRow> bookings, int roomCount, DateTime dayStartUtc)
        {
            if (roomCount == 0)
            {
                return 0;
            }

            var windowStart = dayStartUtc.AddHours(WorkStartHour);
            var windowEnd = dayStartUtc.AddHours(WorkEndHour);
            var booked = bookings
                .Select(b => (Start: b.Start > windowStart ? b.Start : windowStart, End: b.End < windowEnd ? b.End : windowEnd))
                .Where(b => b.End > b.Start)
                .Sum(b => (b.End - b.Start).TotalHours);
            var capacity = roomCount * (WorkEndHour - WorkStartHour);
            return (int)Math.Round(Math.Min(booked / capacity, 1) * 100);
        }
    }
}
