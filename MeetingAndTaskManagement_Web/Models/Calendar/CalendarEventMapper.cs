using MeetingAndTaskManagement_Contracts.DTO.Calendar;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Web.Models.Meetings;
using MeetingAndTaskManagement_Web.Models.Tasks;

namespace MeetingAndTaskManagement_Web.Models.Calendar
{
    // Đổi sự kiện lịch của API sang định dạng FullCalendar. Màu theo SRS 9.1: cuộc họp xanh dương, Nháp viền nét đứt,
    // hạn chót công việc cam, công việc quá hạn đỏ
    public static class CalendarEventMapper
    {
        private const string LocalFormat = "yyyy-MM-ddTHH:mm:ss";

        public static object ToFullCalendar(CalendarEventDTO e)
        {
            return e.Kind is CalendarEventKinds.Meeting or CalendarEventKinds.RoomBooking ? Meeting(e) : TaskDeadline(e);
        }

        private static object Meeting(CalendarEventDTO e)
        {
            var status = e.MeetingStatus ?? MeetingStatus.Scheduled;
            var classes = new List<string> { "cal-meeting" };
            if (status == MeetingStatus.Draft)
            {
                classes.Add("cal-draft");
            }
            else if (status == MeetingStatus.Closed)
            {
                classes.Add("cal-closed");
            }
            else if (e.MyResponse is ParticipantResponse.Pending or ParticipantResponse.Tentative)
            {
                classes.Add("cal-unconfirmed");
            }

            return new
            {
                id = e.Id,
                title = e.Kind == CalendarEventKinds.RoomBooking ? "Đặt phòng · " + e.Title : e.Title,
                start = VietnamTime.FromUtc(e.Start).ToString(LocalFormat),
                end = VietnamTime.FromUtc(e.End).ToString(LocalFormat),
                allDay = false,
                classNames = classes,
                editable = e.CanMove,
                extendedProps = new
                {
                    kind = e.Kind,
                    entityId = e.EntityId,
                    roomName = e.RoomName,
                    status = status.ToString(),
                    link = e.Link,
                    summary = new[]
                    {
                        Row("Thời gian", VietnamTime.Range(e.Start, e.End)),
                        Row("Trạng thái", MeetingLabels.Status(status)),
                        Row("Hình thức", e.MeetingType == null ? null : MeetingLabels.Type(e.MeetingType.Value)),
                        Row("Phòng họp", e.RoomName),
                        Row("Liên kết họp", e.OnlineLink),
                        Row("Phản hồi của bạn", e.MyResponse == null || status == MeetingStatus.Draft ? null : MeetingLabels.Response(e.MyResponse.Value))
                    }.Where(r => r != null)
                }
            };
        }

        private static object TaskDeadline(CalendarEventDTO e)
        {
            var due = e.DueDate!.Value;
            return new
            {
                id = e.Id,
                title = e.Title,
                start = due.ToString("yyyy-MM-dd"),
                allDay = true,
                classNames = new[] { "cal-task", e.IsOverdue ? "cal-task-overdue" : string.Empty }.Where(c => c.Length > 0),
                editable = false,
                extendedProps = new
                {
                    kind = e.Kind,
                    entityId = e.EntityId,
                    link = e.Link,
                    summary = new[]
                    {
                        Row("Hạn chót", TaskLabels.Date(due) + (e.IsOverdue ? " (quá hạn)" : string.Empty)),
                        Row("Trạng thái", e.TaskStatus == null ? null : TaskLabels.Status(e.TaskStatus.Value)),
                        Row("Độ ưu tiên", e.TaskPriority == null ? null : TaskLabels.Priority(e.TaskPriority.Value))
                    }.Where(r => r != null)
                }
            };
        }

        private static object? Row(string label, string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : new { label, value };
    }
}
