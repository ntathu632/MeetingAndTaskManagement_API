using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Repositories.Reports;
using MeetingAndTaskManagement_API.Services.Users;
using MeetingAndTaskManagement_API.Services.System;
using MeetingAndTaskManagement_Contracts.DTO.Reports;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Reports
{
    public class ReportService : IReportService
    {
        // BR-GEN-01: ngày tính theo giờ Việt Nam (UTC+7)
        private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

        private readonly IReportRepository _reportRepository;
        private readonly IDepartmentService _departmentService;
        private readonly ISystemSettingsService _settingsService;
        private readonly TimeProvider _timeProvider;

        public ReportService(IReportRepository reportRepository, IDepartmentService departmentService, ISystemSettingsService settingsService, TimeProvider timeProvider)
        {
            _reportRepository = reportRepository;
            _departmentService = departmentService;
            _settingsService = settingsService;
            _timeProvider = timeProvider;
        }

        // FR-RPT-02, BR-RPT-01, BR-RPT-03: Admin xem tất cả; trưởng phòng xem công việc của nhân viên phòng ban mình quản lý;
        // trưởng dự án xem công việc của dự án mình là trưởng. Người khác → 403
        public async Task<TaskReportDTO> GetTaskReportAsync(int userId, bool isAdmin, TaskReportQueryDTO query)
        {
            var (from, to) = ValidateRange(query.From, query.To);
            var groupBy = (query.GroupBy ?? string.Empty).ToLowerInvariant();
            if (groupBy is not (TaskReportGroupBy.Department or TaskReportGroupBy.Project or TaskReportGroupBy.User))
            {
                throw new AppException(ErrorCodes.ValidationError, "Nhóm theo phải là department, project hoặc user");
            }

            var managedIds = isAdmin ? new List<int>() : await _departmentService.GetManagedDepartmentIdsAsync(userId);
            var ledProjectIds = isAdmin ? new List<int>() : await _reportRepository.GetLedProjectIdsAsync(userId);
            if (!isAdmin
                && (managedIds.Count == 0 && ledProjectIds.Count == 0
                    || query.DepartmentId != null && !managedIds.Contains(query.DepartmentId.Value)
                    || query.ProjectId != null && !ledProjectIds.Contains(query.ProjectId.Value)))
            {
                throw new AppException(ErrorCodes.Forbidden);
            }

            var rows = await _reportRepository.GetTasksAsync(new TaskReportCriteria(
                from, to, StartOfDayUtc(from), StartOfDayUtc(to.AddDays(1)), isAdmin, managedIds, ledProjectIds, query.DepartmentId, query.ProjectId));
            var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime + VietnamOffset);

            var groups = groupBy switch
            {
                TaskReportGroupBy.Project => rows.GroupBy(r => (Key: r.ProjectId, Name: r.ProjectName ?? "Không thuộc dự án")),
                TaskReportGroupBy.User => rows.GroupBy(r => (Key: (int?)r.AssigneeId, Name: r.AssigneeName)),
                _ => rows.GroupBy(r => (Key: r.DepartmentId, Name: r.DepartmentName ?? "Chưa có phòng ban"))
            };

            return new TaskReportDTO
            {
                From = from,
                To = to,
                GroupBy = groupBy,
                Rows = groups.Select(g => Summarize(g.Key.Key, g.Key.Name, g, today)).OrderBy(r => r.Name).ToList(),
                Totals = Summarize(null, "Tổng", rows, today)
            };
        }

        // FR-RPT-03, BR-RPT-02, BR-RPT-03: Admin xem mọi phòng ban; trưởng phòng xem phòng ban mình quản lý. Người khác → 403
        public async Task<MeetingReportDTO> GetMeetingReportAsync(int userId, bool isAdmin, MeetingReportQueryDTO query)
        {
            var (from, to) = ValidateRange(query.From, query.To);
            var managedIds = isAdmin ? new List<int>() : await _departmentService.GetManagedDepartmentIdsAsync(userId);
            if (!isAdmin && managedIds.Count == 0)
            {
                throw new AppException(ErrorCodes.Forbidden);
            }

            var departments = (await _reportRepository.GetDepartmentsAsync())
                .Where(d => isAdmin || managedIds.Contains(d.Id))
                .ToList();
            if (query.DepartmentId != null)
            {
                if (departments.All(d => d.Id != query.DepartmentId))
                {
                    throw new AppException(isAdmin ? ErrorCodes.NotFound : ErrorCodes.Forbidden);
                }
                departments = departments.Where(d => d.Id == query.DepartmentId).ToList();
            }

            var meetings = await _reportRepository.GetMeetingsAsync(StartOfDayUtc(from), StartOfDayUtc(to.AddDays(1)));
            var rows = departments.Select(department =>
            {
                var organized = meetings.Where(m => !m.IsRoomBooking && m.OrganizerDepartmentId == department.Id).ToList();
                var closed = meetings.Where(m => !m.IsRoomBooking && m.Status == MeetingStatus.Closed).ToList();
                var employeeHours = 0.0;
                var present = 0;
                var marked = 0;
                foreach (var meeting in closed)
                {
                    var hours = (meeting.EndTime - meeting.StartTime).TotalHours;
                    foreach (var attendance in meeting.Attendances.Where(a => a.DepartmentId == department.Id))
                    {
                        marked++;
                        if (attendance.Attendance == Attendance.Present)
                        {
                            present++;
                            employeeHours += hours;
                        }
                    }
                }

                return new MeetingReportRowDTO
                {
                    DepartmentId = department.Id,
                    DepartmentName = department.Name,
                    MeetingCount = organized.Count,
                    ScheduledHours = Round(organized.Sum(m => (m.EndTime - m.StartTime).TotalHours)),
                    EmployeeHours = Round(employeeHours),
                    PresentCount = present,
                    MarkedCount = marked,
                    AttendanceRate = marked == 0 ? null : Round((double)present / marked, 4)
                };
            }).ToList();

            return new MeetingReportDTO { From = from, To = to, Rows = rows };
        }

        // FR-RPT-05, BR-RPT-02, BR-RPT-03: chỉ Admin
        public async Task<RoomReportDTO> GetRoomReportAsync(bool isAdmin, RoomReportQueryDTO query)
        {
            if (!isAdmin)
            {
                throw new AppException(ErrorCodes.Forbidden);
            }

            var (from, to) = ValidateRange(query.From, query.To);
            var rooms = await _reportRepository.GetRoomsAsync();
            if (query.RoomId != null)
            {
                rooms = rooms.Where(r => r.Id == query.RoomId).ToList();
                if (rooms.Count == 0)
                {
                    throw new AppException(ErrorCodes.NotFound);
                }
            }

            // BR-RPT-02: giờ và ngày làm việc lấy từ cấu hình hệ thống (FR-SYS-02)
            var settings = await _settingsService.GetAsync();
            var workdayHours = (TimeOnly.Parse(settings.WorkdayEnd) - TimeOnly.Parse(settings.WorkdayStart)).TotalHours;
            var workingDays = CountWorkingDays(from, to, settings.WorkingDays);
            var availableHours = workdayHours * workingDays;
            var meetings = await _reportRepository.GetMeetingsAsync(StartOfDayUtc(from), StartOfDayUtc(to.AddDays(1)));

            return new RoomReportDTO
            {
                From = from,
                To = to,
                WorkdayHours = workdayHours,
                WorkingDays = workingDays,
                Rows = rooms.Select(room =>
                {
                    var used = meetings.Where(m => m.RoomId == room.Id).ToList();
                    var usedHours = used.Sum(m => (m.EndTime - m.StartTime).TotalHours);
                    return new RoomReportRowDTO
                    {
                        RoomId = room.Id,
                        RoomName = room.Name,
                        MeetingCount = used.Count,
                        UsedHours = Round(usedHours),
                        AvailableHours = Round(availableHours),
                        UtilizationRate = availableHours == 0 ? 0 : Round(usedHours / availableHours, 4)
                    };
                }).ToList()
            };
        }

        // BR-RPT-03: khoảng ngày bắt buộc, từ ≤ đến, tối đa 366 ngày
        private static (DateOnly From, DateOnly To) ValidateRange(DateOnly? from, DateOnly? to)
        {
            if (from == null || to == null)
            {
                throw new AppException(ErrorCodes.ValidationError, "Vui lòng chọn khoảng ngày cần báo cáo");
            }
            if (to < from)
            {
                throw new AppException(ErrorCodes.ValidationError, "Đến ngày không được trước từ ngày");
            }
            if (to.Value.DayNumber - from.Value.DayNumber + 1 > ReportLimits.MaxDays)
            {
                throw new AppException(ErrorCodes.ValidationError, $"Chỉ báo cáo được tối đa {ReportLimits.MaxDays} ngày một lần");
            }

            return (from.Value, to.Value);
        }

        // 00:00 giờ Việt Nam của một ngày, đổi sang UTC
        private static DateTime StartOfDayUtc(DateOnly date) => date.ToDateTime(TimeOnly.MinValue) - VietnamOffset;

        private static int CountWorkingDays(DateOnly from, DateOnly to, IReadOnlyCollection<int> workingDays)
        {
            var count = 0;
            for (var day = from; day <= to; day = day.AddDays(1))
            {
                if (workingDays.Contains(((int)day.DayOfWeek + 6) % 7 + 1))
                {
                    count++;
                }
            }

            return count;
        }

        // BR-RPT-01
        private static TaskReportRowDTO Summarize(int? key, string name, IEnumerable<TaskReportRow> tasks, DateOnly today)
        {
            var list = tasks.ToList();
            var done = list.Count(t => t.Status == WorkTaskStatus.Done);
            var withDueDate = list.Where(t => t.DueDate != null).ToList();
            var onTime = withDueDate.Count(t => IsOnTime(t));

            return new TaskReportRowDTO
            {
                Key = key,
                Name = name,
                Total = list.Count,
                Done = done,
                Open = list.Count(t => t.Status is WorkTaskStatus.Todo or WorkTaskStatus.InProgress or WorkTaskStatus.Review),
                NoDueDate = list.Count - withDueDate.Count,
                OnTime = onTime,
                Late = withDueDate.Count(t => t.Status == WorkTaskStatus.Done) - onTime,
                Overdue = withDueDate.Count(t => t.Status is not (WorkTaskStatus.Done or WorkTaskStatus.Cancelled) && today > t.DueDate),
                CompletionRate = list.Count == 0 ? 0 : Round((double)done / list.Count, 4)
            };
        }

        // Đúng hạn: Done và ngày hoàn thành (giờ Việt Nam) không sau hạn chót
        private static bool IsOnTime(TaskReportRow task)
        {
            return task.Status == WorkTaskStatus.Done
                && task.CompletedAt != null
                && DateOnly.FromDateTime(task.CompletedAt.Value + VietnamOffset) <= task.DueDate;
        }

        private static double Round(double value, int digits = 2) => Math.Round(value, digits);
    }
}
