using Ical.Net;
using IcsCalendar = Ical.Net.Calendar;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Serialization;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Services.Meetings
{
    // FR-MTG-16: xuất cuộc họp ra file .ics (RFC 5545) mở được bằng Google Calendar và Outlook
    public static class MeetingIcs
    {
        private const string VietnamZone = "Asia/Ho_Chi_Minh";
        private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

        // Cuộc họp đơn: giờ UTC. Chuỗi lặp: một sự kiện gốc kèm RRULE (tính theo giờ Việt Nam để "thứ Hai" đúng thứ Hai ở Việt Nam),
        // buổi đã hủy thành EXDATE, buổi đã dời hoặc đổi thông tin thành sự kiện ngoại lệ có RECURRENCE-ID
        public static string Build(Meeting meeting, IReadOnlyList<Meeting> seriesMeetings)
        {
            var calendar = new IcsCalendar();
            calendar.ProductId = "-//MeetSpace//Meeting//VI";
            calendar.AddProperty("X-WR-CALNAME", "MeetSpace");

            if (meeting.Series == null || seriesMeetings.Count == 0)
            {
                calendar.Events.Add(BuildSingle(meeting));
            }
            else
            {
                calendar.AddTimeZone(VietnamTimeZone());
                AddSeries(calendar, meeting.Series, seriesMeetings);
            }

            return new CalendarSerializer().SerializeToString(calendar) ?? string.Empty;
        }

        // Việt Nam không dùng giờ mùa hè nên múi giờ là một độ lệch cố định +07:00; khai báo gọn thay vì dùng quy tắc lịch sử của cơ sở dữ liệu múi giờ
        private static VTimeZone VietnamTimeZone()
        {
            var zone = new VTimeZone(VietnamZone);
zone.TimeZoneInfos.Add(new VTimeZoneInfo
            {
                Name = "STANDARD",
                Start = new CalDateTime(1970, 1, 1, 0, 0, 0),
                OffsetFrom = new UtcOffset("+0700"),
                OffsetTo = new UtcOffset("+0700"),
                TimeZoneName = "+07"
            });
            return zone;
        }

        private static CalendarEvent BuildSingle(Meeting meeting)
        {
            var calendarEvent = new CalendarEvent
            {
                Uid = $"meeting-{meeting.Id}@meetspace",
                Start = new CalDateTime(DateTime.SpecifyKind(meeting.StartTime, DateTimeKind.Utc)),
                End = new CalDateTime(DateTime.SpecifyKind(meeting.EndTime, DateTimeKind.Utc)),
                Status = meeting.Status == MeetingStatus.Cancelled ? "CANCELLED" : "CONFIRMED"
            };
            Fill(calendarEvent, meeting);
            return calendarEvent;
        }

        private static void AddSeries(IcsCalendar calendar, MeetingSeries series, IReadOnlyList<Meeting> meetings)
        {
            var ordered = meetings.OrderBy(m => m.OriginalStartTime ?? m.StartTime).ToList();
            var template = ordered.FirstOrDefault(m => m.Status != MeetingStatus.Cancelled) ?? ordered[0];
            var firstOriginal = ordered[0].OriginalStartTime ?? ordered[0].StartTime;
            var uid = $"series-{series.Id}@meetspace";
            var duration = template.EndTime - template.StartTime;

            var master = new CalendarEvent
            {
                Uid = uid,
                Start = Local(firstOriginal),
                End = Local(firstOriginal + duration),
                RecurrenceRule = new RecurrencePattern(ToIcsRule(series.RecurrenceRule)),
                Status = "CONFIRMED"
            };
            Fill(master, template);

            foreach (var occurrence in ordered)
            {
                var original = occurrence.OriginalStartTime ?? occurrence.StartTime;
                if (occurrence.Status == MeetingStatus.Cancelled)
                {
                    master.ExceptionDates.Add(Local(original));
                }
                else if (occurrence.StartTime != original || occurrence.EndTime - occurrence.StartTime != duration || Differs(occurrence, template))
                {
                    var exception = new CalendarEvent
                    {
                        Uid = uid,
                        RecurrenceIdentifier = new RecurrenceIdentifier(Local(original)),
                        Start = Local(occurrence.StartTime),
                        End = Local(occurrence.EndTime),
                        Status = "CONFIRMED"
                    };
                    Fill(exception, occurrence);
                    calendar.Events.Add(exception);
                }
            }
            calendar.Events.Add(master);
        }

        private static bool Differs(Meeting a, Meeting b) =>
            a.Title != b.Title || a.Description != b.Description || a.RoomId != b.RoomId || a.OnlineLink != b.OnlineLink;

        private static void Fill(CalendarEvent calendarEvent, Meeting meeting)
        {
            calendarEvent.Summary = meeting.Title;
            if (!string.IsNullOrWhiteSpace(meeting.Description))
            {
                calendarEvent.Description = meeting.Description;
            }
            var location = meeting.Room?.Name ?? meeting.OnlineLink;
            if (!string.IsNullOrWhiteSpace(location))
            {
                calendarEvent.Location = location;
            }
        }

        // Thời điểm UTC → giờ Việt Nam có TZID
        private static CalDateTime Local(DateTime utc) =>
            new(DateTime.SpecifyKind(utc + VietnamOffset, DateTimeKind.Unspecified), VietnamZone);

        // Quy tắc đã chuẩn hóa lưu UNTIL theo giờ Việt Nam không hậu tố Z; giữ nguyên để khớp DTSTART có TZID
        private static string ToIcsRule(string rule) => rule;
    }
}
