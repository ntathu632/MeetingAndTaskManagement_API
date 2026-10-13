using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Calendar;
using MeetingAndTaskManagement_API.Services.Meetings;
using MeetingAndTaskManagement_Contracts.DTO.Calendar;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Calendar
{
    public class CalendarService : ICalendarService
    {
        // BR-GEN-01: ngày tính theo giờ Việt Nam (UTC+7)
        private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

        private readonly ICalendarRepository _calendarRepository;
        private readonly TimeProvider _timeProvider;

        public CalendarService(ICalendarRepository calendarRepository, TimeProvider timeProvider)
        {
            _calendarRepository = calendarRepository;
            _timeProvider = timeProvider;
        }

        public async Task<List<CalendarEventDTO>> GetEventsAsync(int userId, CalendarQueryDTO query)
        {
            if (query.From == null || query.To == null)
            {
                throw new AppException(ErrorCodes.ValidationError, "Vui lòng chọn khoảng thời gian cần xem");
            }
            var from = query.From.Value.UtcDateTime;
            var to = query.To.Value.UtcDateTime;
            if (to <= from)
            {
                throw new AppException(ErrorCodes.ValidationError, "Thời gian kết thúc phải sau thời gian bắt đầu");
            }
            if ((to - from).TotalDays > CalendarQueryDTO.MaxDays)
            {
                throw new AppException(ErrorCodes.ValidationError, $"Chỉ xem được tối đa {CalendarQueryDTO.MaxDays} ngày một lần");
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var today = DateOnly.FromDateTime(now + VietnamOffset);
            var meetings = await _calendarRepository.GetMeetingsAsync(userId, from, to);
            var tasks = await _calendarRepository.GetTasksDueAsync(
                userId, DateOnly.FromDateTime(from + VietnamOffset), DateOnly.FromDateTime(to + VietnamOffset - TimeSpan.FromTicks(1)));

            var events = meetings
                .Where(meeting => meeting.Participants.Any(participant => participant.UserId == userId
                    && participant.Response == ParticipantResponse.Accepted))
                .Select(m => ToEvent(m, userId, now)).Concat(tasks.Select(t => ToEvent(t, today))).ToList();
            return events.OrderBy(e => e.Start).ThenBy(e => e.Id).ToList();
        }

        private static CalendarEventDTO ToEvent(Meeting meeting, int userId, DateTime now)
        {
            var self = meeting.Participants.FirstOrDefault(p => p.UserId == userId);
            return new CalendarEventDTO
            {
                Id = $"m-{meeting.Id}",
                Kind = meeting.IsRoomBooking ? CalendarEventKinds.RoomBooking : CalendarEventKinds.Meeting,
                EntityId = meeting.Id,
                Title = meeting.Title,
                Start = meeting.StartTime,
                End = meeting.EndTime,
                Link = meeting.IsRoomBooking ? $"/Rooms/Booking/{meeting.Id}" : $"/Meetings/Details/{meeting.Id}",
                MeetingStatus = meeting.Status,
                MeetingType = meeting.Type,
                RoomName = meeting.Room?.Name,
                OnlineLink = meeting.OnlineLink,
                MyResponse = self?.Response,
                IsPrivate = meeting.IsPrivate,
                CanMove = !meeting.IsRoomBooking && MeetingService.ComputeAllowedActions(meeting, userId, isAdmin: false, now).Contains(MeetingActions.Edit)
            };
        }

        // Hạn chót là sự kiện cả ngày: bắt đầu lúc 00:00 giờ Việt Nam của ngày hạn chót
        private static CalendarEventDTO ToEvent(WorkTask task, DateOnly today)
        {
            var due = task.DueDate!.Value;
            var start = DateTime.SpecifyKind(due.ToDateTime(TimeOnly.MinValue) - VietnamOffset, DateTimeKind.Utc);
            return new CalendarEventDTO
            {
                Id = $"t-{task.Id}",
                Kind = CalendarEventKinds.Task,
                EntityId = task.Id,
                Title = task.Title,
                Start = start,
                End = start.AddDays(1),
                AllDay = true,
                Link = $"/Tasks/Details/{task.Id}",
                TaskStatus = task.Status,
                TaskPriority = task.Priority,
                DueDate = due,
                IsOverdue = due < today
            };
        }
    }
}
