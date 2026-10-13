using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Calendar;
using MeetingAndTaskManagement_API.Services.Calendar;
using MeetingAndTaskManagement_Contracts.DTO.Calendar;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Tests.Services.Calendar
{
    public class CalendarServiceTests
    {
        private const int UserId = 5;

        // Thứ Hai 2026-10-12 08:00 giờ Việt Nam
        private static readonly DateTimeOffset Now = new(2026, 10, 12, 1, 0, 0, TimeSpan.Zero);

        private static DateTime Vn(int day, int hour, int minute = 0) =>
            DateTime.SpecifyKind(new DateTime(2026, 10, day, hour, minute, 0).AddHours(-7), DateTimeKind.Utc);

        private static CalendarService NewService(FakeCalendarRepository repository) => new(repository, new FixedTimeProvider(Now));

        private static CalendarQueryDTO Range(int fromDay = 12, int toDay = 19) => new()
        {
            From = new DateTimeOffset(Vn(fromDay, 0)),
            To = new DateTimeOffset(Vn(toDay, 0))
        };

        private static Meeting NewMeeting(int id, string title, DateTime start, DateTime end, MeetingStatus status = MeetingStatus.Scheduled,
            int organizerId = 9, ParticipantResponse? response = ParticipantResponse.Accepted) => new()
        {
            Id = id,
            Title = title,
            StartTime = start,
            EndTime = end,
            Status = status,
            OrganizerId = organizerId,
            ChairId = organizerId,
            Type = MeetingType.Offline,
            Room = new Room { Id = 1, Name = "Phòng M1" },
            Participants = response == null ? new List<MeetingParticipant>() : new List<MeetingParticipant> { new() { MeetingId = id, UserId = UserId, Response = response.Value } }
        };

        private static WorkTask NewTask(int id, string title, DateOnly due, WorkTaskStatus status = WorkTaskStatus.InProgress) => new()
        {
            Id = id,
            Title = title,
            DueDate = due,
            Status = status,
            Priority = TaskPriority.High,
            AssigneeId = UserId
        };

        [Theory]
        [InlineData(ParticipantResponse.Pending)]
        [InlineData(ParticipantResponse.Tentative)]
        [InlineData(ParticipantResponse.Declined)]
        public async Task MeetingAppearsOnlyAfterAcceptingInvitation(ParticipantResponse initialResponse)
        {
            var repository = new FakeCalendarRepository();
            var meeting = NewMeeting(1, "Họp kế hoạch", Vn(13, 9), Vn(13, 10), response: initialResponse);
            repository.Meetings.Add(meeting);
            var service = NewService(repository);
            Assert.Empty(await service.GetEventsAsync(UserId, Range()));

            meeting.Participants.Single().Response = ParticipantResponse.Accepted;
            var accepted = Assert.Single(await service.GetEventsAsync(UserId, Range()));
            Assert.Equal("m-1", accepted.Id);

            meeting.Participants.Single().Response = ParticipantResponse.Declined;
            Assert.Empty(await service.GetEventsAsync(UserId, Range()));
        }

        [Fact]
        public async Task Returns_MeetingsAndTaskDeadlines_SortedByStart_WithLinksAndSummaryData()
        {
            var repository = new FakeCalendarRepository();
            repository.Meetings.Add(NewMeeting(2, "Lập kế hoạch sprint 4", Vn(14, 9), Vn(14, 10)));
            repository.Meetings.Add(NewMeeting(1, "Giao ban đầu tuần", Vn(12, 8, 30), Vn(12, 9)));
            repository.Tasks.Add(NewTask(7, "Viết tài liệu hướng dẫn", new DateOnly(2026, 10, 13)));
            var service = NewService(repository);

            var events = await service.GetEventsAsync(UserId, Range());

            Assert.Equal(new[] { "m-1", "t-7", "m-2" }, events.Select(e => e.Id));
            var meeting = events[0];
            Assert.Equal(CalendarEventKinds.Meeting, meeting.Kind);
            Assert.Equal("/Meetings/Details/1", meeting.Link);
            Assert.Equal("Phòng M1", meeting.RoomName);
            Assert.Equal(ParticipantResponse.Accepted, meeting.MyResponse);
            Assert.Equal(MeetingStatus.Scheduled, meeting.MeetingStatus);
            Assert.False(meeting.AllDay);
            var task = events[1];
            Assert.Equal(CalendarEventKinds.Task, task.Kind);
            Assert.Equal("/Tasks/Details/7", task.Link);
            Assert.True(task.AllDay);
            Assert.Equal(Vn(13, 0), task.Start);
            Assert.Equal(Vn(14, 0), task.End);
            Assert.Equal(TaskPriority.High, task.TaskPriority);
            Assert.False(task.IsOverdue);
        }

        [Fact]
        public async Task TaskDeadline_IsOverdue_OnlyWhenBeforeTodayInVietnam()
        {
            var repository = new FakeCalendarRepository();
            repository.Tasks.Add(NewTask(1, "Hôm qua", new DateOnly(2026, 10, 11)));
            repository.Tasks.Add(NewTask(2, "Hôm nay", new DateOnly(2026, 10, 12)));
            var service = NewService(repository);

            var events = await service.GetEventsAsync(UserId, Range(fromDay: 10));

            Assert.True(events.Single(e => e.Id == "t-1").IsOverdue);
            Assert.False(events.Single(e => e.Id == "t-2").IsOverdue);
        }

        [Fact]
        public async Task QueriesTheRepositoryWithTheRequestedRangeAndVietnamDates()
        {
            var repository = new FakeCalendarRepository();
            var service = NewService(repository);

            await service.GetEventsAsync(UserId, Range(fromDay: 12, toDay: 19));

            Assert.Equal(Vn(12, 0), repository.LastMeetingFrom);
            Assert.Equal(Vn(19, 0), repository.LastMeetingTo);
            Assert.Equal(new DateOnly(2026, 10, 12), repository.LastTaskFrom);
            Assert.Equal(new DateOnly(2026, 10, 18), repository.LastTaskTo);
            Assert.Equal(UserId, repository.LastUserId);
        }

        [Fact]
        public async Task CanMove_ForTheOrganizer_NotForOrdinaryParticipants()
        {
            var repository = new FakeCalendarRepository();
            repository.Meetings.Add(NewMeeting(1, "Do tôi tổ chức", Vn(13, 9), Vn(13, 10), organizerId: UserId));
            repository.Meetings.Add(NewMeeting(2, "Tôi được mời", Vn(13, 11), Vn(13, 12)));
            repository.Meetings.Add(NewMeeting(4, "Đã kết thúc", Vn(13, 16), Vn(13, 17), MeetingStatus.Closed, organizerId: UserId));
            var service = NewService(repository);

            var events = await service.GetEventsAsync(UserId, Range());

            Assert.True(events.Single(e => e.Id == "m-1").CanMove);
            Assert.False(events.Single(e => e.Id == "m-2").CanMove);
            Assert.False(events.Single(e => e.Id == "m-4").CanMove);
        }

        [Fact]
        public async Task Accepts62Days_AndRejectsMissingReversedOrLongerRanges()
        {
            var service = NewService(new FakeCalendarRepository());
            var start = new DateTimeOffset(Vn(1, 0));

            await service.GetEventsAsync(UserId, new CalendarQueryDTO { From = start, To = start.AddDays(62) });

            foreach (var query in new[]
            {
                new CalendarQueryDTO(),
                new CalendarQueryDTO { From = start },
                new CalendarQueryDTO { From = start, To = start },
                new CalendarQueryDTO { From = start.AddDays(1), To = start },
                new CalendarQueryDTO { From = start, To = start.AddDays(62).AddMinutes(1) }
            })
            {
                var exception = await Assert.ThrowsAsync<AppException>(() => service.GetEventsAsync(UserId, query));
                Assert.Equal(ErrorCodes.ValidationError, exception.Code);
            }
        }

        private class FixedTimeProvider : TimeProvider
        {
            private readonly DateTimeOffset _now;

            public FixedTimeProvider(DateTimeOffset now)
            {
                _now = now;
            }

            public override DateTimeOffset GetUtcNow() => _now;
        }

        private class FakeCalendarRepository : ICalendarRepository
        {
            public List<Meeting> Meetings { get; } = new();
            public List<WorkTask> Tasks { get; } = new();
            public int LastUserId { get; private set; }
            public DateTime LastMeetingFrom { get; private set; }
            public DateTime LastMeetingTo { get; private set; }
            public DateOnly LastTaskFrom { get; private set; }
            public DateOnly LastTaskTo { get; private set; }

            public Task<List<Meeting>> GetMeetingsAsync(int userId, DateTime fromUtc, DateTime toUtc)
            {
                LastUserId = userId;
                LastMeetingFrom = fromUtc;
                LastMeetingTo = toUtc;
                return Task.FromResult(Meetings.ToList());
            }

            public Task<List<WorkTask>> GetTasksDueAsync(int userId, DateOnly fromDate, DateOnly toDate)
            {
                LastTaskFrom = fromDate;
                LastTaskTo = toDate;
                return Task.FromResult(Tasks.Where(t => t.DueDate >= fromDate && t.DueDate <= toDate).ToList());
            }
        }
    }
}
