using MeetingAndTaskManagement_Contracts.DTO.Calendar;

namespace MeetingAndTaskManagement_API.Services.Calendar
{
    public interface ICalendarService
    {
        // FR-CAL-01, 02: sự kiện lịch cá nhân (cuộc họp và hạn chót công việc), tối đa 62 ngày
        Task<List<CalendarEventDTO>> GetEventsAsync(int userId, CalendarQueryDTO query);
    }
}
