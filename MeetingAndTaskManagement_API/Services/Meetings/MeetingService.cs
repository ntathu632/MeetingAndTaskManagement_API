using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Meetings;
using MeetingAndTaskManagement_API.Services.Notifications;
using MeetingAndTaskManagement_API.Services.System;
using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Meetings;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Meetings
{
    public class MeetingService : IMeetingService
    {
        // BR-MTG-22: thời gian giữ phòng chờ hoàn tất cuộc họp
        private const int HoldMinutes = 30;
        // BR-MTG-01
        private static readonly TimeSpan MaxDuration = TimeSpan.FromHours(24);
        private const int BookingWindowDays = 180;
        // BR-MTG-15
        private const int MaxParticipants = 500;
        // FR-MTG-03: số phòng trống gợi ý kèm lỗi trùng phòng
        private const int MaxSuggestedRooms = 5;

        private readonly IMeetingRepository _meetingRepository;
        private readonly TimeProvider _timeProvider;
        // BR-GEN-01: ngày tính theo giờ Việt Nam (UTC+7)
        private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

        private readonly INotificationService _notificationService;
        private readonly IActivityLogService _activityLogService;
        private const string EntityType = "Meeting";

        public MeetingService(IMeetingRepository meetingRepository, TimeProvider timeProvider, INotificationService notificationService, IActivityLogService activityLogService)
        {
            _meetingRepository = meetingRepository;
            _timeProvider = timeProvider;
            _notificationService = notificationService;
            _activityLogService = activityLogService;
        }

        // BR-SYS-01: ghi nhật ký sau khi thao tác đã lưu; Admin không giữ vai trò người tổ chức hoặc chủ trì thì đánh dấu thao tác ngoài vai trò
        private Task LogAsync(string action, Meeting meeting, int userId, bool isAdmin, string detail)
        {
            var adminOverride = isAdmin && meeting.OrganizerId != userId && meeting.ChairId != userId;
            return _activityLogService.LogAsync(action, userId, EntityType, meeting.Id, detail, adminOverride);
        }

        // FR-MTG-01, 02, 03, 04, 14, 18, 20, 21, 23
        public Task<MeetingCreateResult> CreateAsync(int organizerId, CreateMeetingRequestDTO request, bool isAdmin = false) =>
            CreateCoreAsync(organizerId, request, isAdmin, replacing: null);

        public async Task<List<MeetingHoldDTO>> GetMyHoldAsync(int userId)
        {
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            await _meetingRepository.ReleaseExpiredHoldsAsync(now);
            var hold = await _meetingRepository.GetActiveHoldAsync(userId, now);
            return hold == null
                ? new List<MeetingHoldDTO>()
                : new List<MeetingHoldDTO> { ToHoldDTO(hold) };
        }

        private static MeetingHoldDTO ToHoldDTO(Meeting hold) => new()
        {
            Id = hold.Id,
            RoomId = hold.RoomId,
            RoomName = hold.Room?.Name,
            StartTime = hold.StartTime,
            EndTime = hold.EndTime,
            HoldExpiresAt = hold.HoldExpiresAt!.Value
        };

        // BR-MTG-23: bắt đầu sớm nhất 15 phút trước giờ họp; quá 15 phút sau giờ họp mà chưa ai mở thì tự hủy
        internal const int StartEarlyMinutes = 15;
        internal const int NoShowCancelMinutes = 15;

        public async Task<List<MeetingStartReminderDTO>> GetMyStartRemindersAsync(int userId)
        {
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var items = await _meetingRepository.GetStartRemindersAsync(userId,
                now.AddMinutes(-NoShowCancelMinutes), now.AddMinutes(StartEarlyMinutes));
            return items.Select(m => new MeetingStartReminderDTO
            {
                Id = m.Id,
                Title = m.Title,
                StartTime = m.StartTime,
                RoomName = m.Room?.Name,
                CanStart = m.OrganizerId == userId || m.ChairId == userId || m.SecretaryId == userId,
                CancelAt = m.StartTime.AddMinutes(NoShowCancelMinutes)
            }).ToList();
        }

        public async Task<int> CancelNoShowMeetingsAsync()
        {
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            // Hủy mọi cuộc họp quá hạn chưa ai mở, kể cả cuộc họp cũ còn sót; chỉ báo người tham dự khi cuộc họp mới quá hạn trong vài giờ gần đây
            var items = await _meetingRepository.GetNoShowMeetingsAsync(now.AddMinutes(-NoShowCancelMinutes), DateTime.MinValue);
            var notifyAfter = now.AddHours(-6);
            var cancelled = 0;
            foreach (var meeting in items)
            {
                meeting.Status = MeetingStatus.Cancelled;
                meeting.CancelReason = "Người chủ trì vắng mặt";
                meeting.CancelledAt = now;
                try
                {
                    await _meetingRepository.SaveChangesAsync();
                }
                catch (ConcurrencyConflictException)
                {
                    // Có người vừa bắt đầu hoặc sửa cuộc họp: bỏ qua, lượt sau xét lại
                    continue;
                }

                cancelled++;
                if (meeting.StartTime < notifyAfter)
                {
                    continue;
                }

                await _notificationService.NotifyAsync(NotificationTypes.MeetingCancelled,
                    meeting.Participants.Select(p => p.UserId).Append(meeting.OrganizerId).Distinct(), null,
                    $"Cuộc họp bị hủy: {meeting.Title}",
                    $"Cuộc họp \"{meeting.Title}\" lúc {FormatTime(meeting.StartTime)} đã bị hủy vì quá {NoShowCancelMinutes} phút mà chưa ai bắt đầu. Lý do: Người chủ trì vắng mặt.",
                    "Meeting", meeting.Id, MeetingLink(meeting.Id));
            }

            return cancelled;
        }

        // Quá giờ kết thúc thì tự chuyển Đang họp sang Đã kết thúc để không còn cuộc họp treo trạng thái; người từng mở lại thì không tự đóng lại
        public async Task<int> CloseOverdueMeetingsAsync()
        {
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var items = await _meetingRepository.GetOverdueInProgressMeetingsAsync(now);
            var closed = 0;
            foreach (var meeting in items)
            {
                meeting.Status = MeetingStatus.Closed;
                try
                {
                    await _meetingRepository.SaveChangesAsync();
                }
                catch (ConcurrencyConflictException)
                {
                    // Có người vừa sửa hoặc kết thúc cuộc họp: bỏ qua, lượt sau xét lại
                    continue;
                }

                closed++;
                await _activityLogService.LogAsync(ActivityActions.MeetingClosed, null, EntityType, meeting.Id,
                    $"Tự động kết thúc cuộc họp \"{meeting.Title}\" vì đã qua giờ kết thúc", false);
                var attended = meeting.Participants
                    .Where(p => p.Response == ParticipantResponse.Accepted || p.Attendance == Attendance.Present)
                    .Select(p => p.UserId);
                await _notificationService.NotifyAsync(NotificationTypes.MeetingClosed, attended, null,
                    $"Cuộc họp đã kết thúc: {meeting.Title}",
                    $"Cuộc họp \"{meeting.Title}\" đã kết thúc.",
                    "Meeting", meeting.Id, MeetingLink(meeting.Id));
            }

            return closed;
        }

        public Task<int> ReleaseExpiredHoldsAsync() =>
            _meetingRepository.ReleaseExpiredHoldsAsync(_timeProvider.GetUtcNow().UtcDateTime);

        // BR-MTG-22: người đặt xác nhận phòng xong (giữ 30 phút) rồi điền đầy đủ thông tin cuộc họp. Lượt giữ được thay bằng cuộc họp thật
        // trong một lần lưu: phòng không bị nhả giữa chừng, và lượt giữ không tự trùng với chính cuộc họp mới
        public async Task<MeetingCreateResult> CompleteBookingAsync(int bookingId, int userId, bool isAdmin, CreateMeetingRequestDTO request)
        {
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            await _meetingRepository.ReleaseExpiredHoldsAsync(now);

            var booking = await _meetingRepository.GetTrackedByIdAsync(bookingId);
            if (booking == null || !CanView(booking, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.NotFound);
            }
            if (!booking.IsRoomBooking || booking.HoldExpiresAt == null)
            {
                throw new AppException(ErrorCodes.ValidationError, "Đây không phải lượt giữ phòng đang chờ hoàn tất cuộc họp");
            }
            if (booking.OrganizerId != userId && !isAdmin)
            {
                throw new AppException(ErrorCodes.Forbidden);
            }
            if (booking.Status != MeetingStatus.Scheduled || booking.HoldExpiresAt <= now)
            {
                throw new AppException(ErrorCodes.RoomHoldExpired);
            }
            if (request.Recurrence != null)
            {
                throw new AppException(ErrorCodes.ValidationError, "Lượt giữ phòng không dùng cho cuộc họp lặp lại");
            }

            // Phòng và giờ lấy từ lượt giữ, không theo dữ liệu gửi lên
            request.IsRoomBooking = false;
            request.HoldForMeeting = false;
            request.SaveAsDraft = false;
            request.ExpectedAttendees = null;
            request.Type = MeetingType.Offline;
            request.OnlineLink = null;
            request.RoomId = booking.RoomId;
            request.StartTime = new DateTimeOffset(DateTime.SpecifyKind(booking.StartTime, DateTimeKind.Utc));
            request.EndTime = new DateTimeOffset(DateTime.SpecifyKind(booking.EndTime, DateTimeKind.Utc));

            return await CreateCoreAsync(booking.OrganizerId, request, isAdmin, replacing: booking);
        }

        private async Task<MeetingCreateResult> CreateCoreAsync(int organizerId, CreateMeetingRequestDTO request, bool isAdmin, Meeting? replacing)
        {
            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
            await _meetingRepository.ReleaseExpiredHoldsAsync(nowUtc);

            // BR-MTG-22: mỗi người chỉ giữ một phòng chờ hoàn tất tại một thời điểm; phải hoàn tất hoặc hủy lượt giữ cũ trước
            if (request.HoldForMeeting)
            {
                var pending = await _meetingRepository.GetActiveHoldAsync(organizerId, nowUtc);
                if (pending != null)
                {
                    throw new AppException(ErrorCodes.HoldPending, extensions: new Dictionary<string, object?>
                    {
                        ["holdId"] = pending.Id,
                        ["roomName"] = pending.Room?.Name,
                        ["holdExpiresAt"] = pending.HoldExpiresAt
                    });
                }
            }

            var prepared = await PrepareNewMeetingAsync(organizerId, request, isAdmin);
            if (prepared.Series != null)
            {
                return await CreateSeriesAsync(organizerId, request, prepared.Meeting, prepared.Series, isAdmin);
            }

            var meeting = prepared.Meeting;

            // BR-MTG-02: Nháp không giữ phòng nên không kiểm tra và không khóa
            var roomToLock = meeting.Status == MeetingStatus.Scheduled ? meeting.RoomId : null;
            await _meetingRepository.RunWithRoomLockAsync(roomToLock, async () =>
            {
                if (meeting.IsRoomBooking)
                {
                    await ValidateRoomAsync(meeting.RoomId);
                    await ValidateBookingCapacityAsync(meeting.RoomId, Math.Max(meeting.ExpectedAttendees ?? 0, meeting.Participants.Select(p => p.UserId).Distinct().Count()));
                    var room = await _meetingRepository.GetRoomAsync(meeting.RoomId!.Value);
                    if (request.BookingEquipmentIds.Any(id => !room!.RoomEquipments.Any(re => re.EquipmentId == id && re.Equipment.IsActive)))
                    {
                        throw new AppException(ErrorCodes.ValidationError, "Thiết bị của phòng đã thay đổi. Hãy chọn lại phòng phù hợp.");
                    }
                }
                if (roomToLock is int roomId && await _meetingRepository.HasRoomConflictAsync(roomId, meeting.StartTime, meeting.EndTime, replacing?.Id))
                {
                    throw await BuildRoomConflictAsync(meeting.StartTime, meeting.EndTime, Math.Max(meeting.ExpectedAttendees ?? 0, meeting.Participants.Count));
                }

                // BR-MTG-04a: người đang bận bị chặn cứng; BR-MTG-04: cảnh báo mềm còn lại, chỉ khi cuộc họp giữ lịch, bỏ qua được bằng ignoreWarnings
                if (meeting.Status == MeetingStatus.Scheduled)
                {
                    await EnsureAvailableAsync(meeting, excludeMeetingId: replacing?.Id);
                }
                if (meeting.Status == MeetingStatus.Scheduled && !request.IgnoreWarnings)
                {
                    await EnsureNoWarningsAsync(meeting, excludeMeetingId: replacing?.Id);
                }

                // BR-MTG-22: cuộc họp thật thay lượt giữ phòng trong cùng một lần lưu
                if (replacing != null)
                {
                    _meetingRepository.Remove(replacing);
                }
                _meetingRepository.Add(meeting);
                await _meetingRepository.SaveChangesAsync();
                return meeting.Id;
            });

            await LogAsync(ActivityActions.MeetingCreated, meeting, organizerId, isAdmin,
                $"Tạo cuộc họp \"{meeting.Title}\" lúc {FormatTime(meeting.StartTime)}" + (meeting.Status == MeetingStatus.Draft ? " (bản nháp)" : "") + (replacing != null ? " từ lượt giữ phòng" : ""));
            if (meeting.Status == MeetingStatus.Scheduled)
            {
                await NotifyInvitedAsync(meeting, meeting.Participants.Select(p => p.UserId), organizerId);
            }

            return new MeetingCreateResult(
                new MeetingCreatedDTO { Id = meeting.Id, OccurrenceCount = 1, Status = meeting.Status },
                ToETag(meeting.RowVersion));
        }

        // FR-MTG-14, BR-MTG-12: sinh sẵn mọi buổi thành bản ghi riêng ở trạng thái Đã lên lịch. Một buổi trùng phòng → không buổi nào được tạo
        private async Task<MeetingCreateResult> CreateSeriesAsync(int organizerId, CreateMeetingRequestDTO request, Meeting first, PreparedSeries series, bool isAdmin)
        {
            var occurrences = BuildOccurrences(first, series);
            await _meetingRepository.RunWithRoomLockAsync(first.RoomId, async () =>
            {
                await EnsureSeriesHasNoRoomConflictAsync(occurrences, first.Participants.Count);

                // BR-MTG-04a: người bận ở bất kỳ buổi nào thì không tạo buổi nào
                foreach (var occurrence in occurrences)
                {
                    await EnsureAvailableAsync(occurrence, excludeMeetingId: null);
                }

                if (!request.IgnoreWarnings)
                {
                    var warnings = await BuildSeriesWarningsAsync(occurrences);
                    if (warnings.Count > 0)
                    {
                        throw new AppException(ErrorCodes.MeetingWarnings, extensions: new Dictionary<string, object?> { ["warnings"] = warnings });
                    }
                }

                foreach (var occurrence in occurrences)
                {
                    _meetingRepository.Add(occurrence);
                }
                await _meetingRepository.SaveChangesAsync();
                return first.Id;
            });

            await LogAsync(ActivityActions.MeetingCreated, first, organizerId, isAdmin,
                $"Tạo chuỗi {occurrences.Count} cuộc họp lặp lại \"{first.Title}\", buổi đầu lúc {FormatTime(first.StartTime)}");
            await NotifyInvitedAsync(first, first.Participants.Select(p => p.UserId), organizerId, occurrences.Count);
            return new MeetingCreateResult(
                new MeetingCreatedDTO { Id = first.Id, SeriesId = first.SeriesId ?? first.Series?.Id, OccurrenceCount = occurrences.Count, Status = first.Status },
                ToETag(first.RowVersion));
        }

        // Buổi đầu là chính cuộc họp mẫu; các buổi sau sao chép thông tin, người tham dự (phản hồi Pending) và agenda
        private static List<Meeting> BuildOccurrences(Meeting first, PreparedSeries series)
        {
            var duration = first.EndTime - first.StartTime;
            var seriesEntity = new MeetingSeries
            {
                RecurrenceRule = series.Rule,
                SeriesStart = first.StartTime,
                CreatedBy = first.OrganizerId,
                CreatedAt = series.CreatedAt
            };

            var result = new List<Meeting>();
            for (var index = 0; index < series.Starts.Count; index++)
            {
                var start = series.Starts[index];
                var meeting = index == 0 ? first : CloneForOccurrence(first);
                meeting.StartTime = start;
                meeting.EndTime = start + duration;
                meeting.OriginalStartTime = start;
                meeting.Series = seriesEntity;
                result.Add(meeting);
            }
            return result;
        }

        private static Meeting CloneForOccurrence(Meeting template) => new()
        {
            Title = template.Title,
            Description = template.Description,
            Type = template.Type,
            RoomId = template.RoomId,
            OnlineLink = template.OnlineLink,
            OrganizerId = template.OrganizerId,
            ChairId = template.ChairId,
            SecretaryId = template.SecretaryId,
            ProjectId = template.ProjectId,
            IsPrivate = template.IsPrivate,
            GuestsCanInviteOthers = template.GuestsCanInviteOthers,
            Status = template.Status,
            CreatedBy = template.CreatedBy,
            Participants = template.Participants.Select(p => new MeetingParticipant
            {
                UserId = p.UserId,
                IsRequired = p.IsRequired,
                Response = p.Response,
                ResponseComment = p.ResponseComment,
                RespondedAt = p.RespondedAt,
                Attendance = p.Attendance,
                InvitedBy = p.InvitedBy,
                InvitedAt = p.InvitedAt
            }).ToList(),
            AgendaItems = template.AgendaItems.Select(a => new MeetingAgendaItem
            {
                Title = a.Title,
                PresenterId = a.PresenterId,
                SortOrder = a.SortOrder,
                CreatedBy = a.CreatedBy
            }).ToList()
        };

        // BR-MTG-02, FR-MTG-14: 409 ROOM_CONFLICT kèm danh sách ngày trùng (theo ngày Việt Nam) và phòng trống thay thế cho buổi trùng đầu tiên
        private async Task EnsureSeriesHasNoRoomConflictAsync(IReadOnlyList<Meeting> occurrences, int participantCount)
        {
            if (occurrences[0].RoomId is not int roomId)
            {
                return;
            }

            var conflicts = new List<Meeting>();
            foreach (var occurrence in occurrences)
            {
                if (await _meetingRepository.HasRoomConflictAsync(roomId, occurrence.StartTime, occurrence.EndTime))
                {
                    conflicts.Add(occurrence);
                }
            }
            if (conflicts.Count == 0)
            {
                return;
            }

            var exception = await BuildRoomConflictAsync(conflicts[0].StartTime, conflicts[0].EndTime, participantCount);
            exception.Extensions["conflictDates"] = conflicts.Select(m => (m.StartTime + VietnamOffset).ToString("yyyy-MM-dd")).ToList();
            throw exception;
        }

        // BR-MTG-04 cho cả chuỗi: mỗi người chỉ được nêu một lần (buổi trùng sớm nhất), sức chứa nêu một lần
        private async Task<List<MeetingWarningDTO>> BuildSeriesWarningsAsync(IReadOnlyList<Meeting> occurrences)
        {
            var merged = new List<MeetingWarningDTO>();
            foreach (var occurrence in occurrences)
            {
                foreach (var warning in await BuildWarningsAsync(occurrence, excludeMeetingId: null))
                {
                    if (!merged.Any(w => w.Code == warning.Code && w.UserId == warning.UserId))
                    {
                        merged.Add(warning);
                    }
                }
            }
            return merged;
        }

        // FR-MTG-05: kiểm tra trước, không lưu và không khóa. Dữ liệu sai vẫn trả 400 như khi tạo.
        // Nháp không giữ phòng và không bị cảnh báo
        public async Task<MeetingCheckResultDTO> CheckAsync(int organizerId, CreateMeetingRequestDTO request, bool isAdmin = false)
        {
            var prepared = await PrepareNewMeetingAsync(organizerId, request, isAdmin);
            var meeting = prepared.Meeting;
            var result = new MeetingCheckResultDTO();
            if (meeting.Status != MeetingStatus.Scheduled)
            {
                return result;
            }

            var occurrences = prepared.Series == null ? new List<Meeting> { meeting } : BuildOccurrences(meeting, prepared.Series);
            if (meeting.RoomId is int roomId)
            {
                foreach (var occurrence in occurrences)
                {
                    if (await _meetingRepository.HasRoomConflictAsync(roomId, occurrence.StartTime, occurrence.EndTime))
                    {
                        result.RoomConflict = true;
                        result.ConflictDates.Add((occurrence.StartTime + VietnamOffset).ToString("yyyy-MM-dd"));
                    }
                }
                if (result.RoomConflict)
                {
                    var firstConflict = occurrences.First(o => result.ConflictDates.Contains((o.StartTime + VietnamOffset).ToString("yyyy-MM-dd")));
                    result.SuggestedRooms = await FindSuggestedRoomsAsync(firstConflict.StartTime, firstConflict.EndTime, meeting.Participants.Count);
                }
            }
            result.Warnings = prepared.Series == null
                ? await BuildWarningsAsync(meeting, excludeMeetingId: null)
                : await BuildSeriesWarningsAsync(occurrences);
            return result;
        }

        // Kiểm tra dữ liệu và dựng cuộc họp mới (BR-MTG-01, 03, 07, 08, 15, 20) mà chưa lưu
        private async Task<PreparedMeeting> PrepareNewMeetingAsync(int organizerId, CreateMeetingRequestDTO request, bool isAdmin)
        {
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var start = request.StartTime!.Value.UtcDateTime;
            var end = request.EndTime!.Value.UtcDateTime;
            var type = request.Type!.Value;
            var status = request.SaveAsDraft ? MeetingStatus.Draft : MeetingStatus.Scheduled;

            ValidateTime(start, end, now, checkWindow: status == MeetingStatus.Scheduled);
            ValidateTypeAndLink(type, request.RoomId, request.OnlineLink);

            if (request.HoldForMeeting && !request.IsRoomBooking)
            {
                throw new AppException(ErrorCodes.ValidationError, "Chỉ lượt đặt phòng mới giữ phòng chờ hoàn tất cuộc họp");
            }
            if (request.IsRoomBooking)
            {
                ValidateBookingOptions(type, request.SaveAsDraft, request.Recurrence != null,
                    request.ChairId is not null && request.ChairId != organizerId,
                    request.SecretaryId, request.ProjectId, request.AgendaItems.Count);
                await ValidateBookingCapacityAsync(request.RoomId, request.ExpectedAttendees);
                request.GuestsCanInviteOthers = false;
            }

            PreparedSeries? series = null;
            if (request.Recurrence != null)
            {
                // BR-MTG-12: chuỗi lặp không có Nháp, mọi buổi đều ở trạng thái Đã lên lịch
                if (request.SaveAsDraft)
                {
                    throw new AppException(ErrorCodes.ValidationError, "Cuộc họp lặp lại không lưu nháp được");
                }

                var rule = MeetingRecurrence.Normalize(request.Recurrence.Rule);
                var starts = MeetingRecurrence.Expand(rule, start);
                // BR-MTG-01: mọi buổi phải nằm trong cửa sổ 180 ngày, chỉ cần kiểm tra buổi cuối
                ValidateTime(starts[^1], starts[^1] + (end - start), now, checkWindow: true);
                series = new PreparedSeries(rule, starts, now);
            }

            var chairId = request.ChairId ?? organizerId;
            var participants = await BuildParticipantsAsync(organizerId, chairId, request, now);
            ValidateAgenda(request.AgendaItems, participants);
            await ValidateRoomAsync(request.RoomId);
            await ValidateProjectAsync(request.ProjectId, organizerId, isAdmin);

            var meeting = new Meeting
            {
                IsRoomBooking = request.IsRoomBooking,
                ExpectedAttendees = request.ExpectedAttendees,
                // Giữ tối đa 30 phút và không quá giờ bắt đầu (qua giờ bắt đầu mà chưa hoàn tất thì nhả phòng)
                HoldExpiresAt = request.HoldForMeeting ? Min(now.AddMinutes(HoldMinutes), start) : null,
                Title = request.Title,
                Description = request.Description,
                StartTime = start,
                EndTime = end,
                Type = type,
                RoomId = request.RoomId,
                OnlineLink = request.OnlineLink,
                OrganizerId = organizerId,
                ChairId = chairId,
                SecretaryId = request.SecretaryId,
                ProjectId = request.ProjectId,
                IsPrivate = request.IsPrivate,
                GuestsCanInviteOthers = request.GuestsCanInviteOthers,
                Status = status,
                CreatedBy = organizerId,
                Participants = participants.Values.ToList(),
                AgendaItems = request.AgendaItems
                    .Select((item, index) => new MeetingAgendaItem
                    {
                        Title = item.Title,
                        PresenterId = item.PresenterId,
                        SortOrder = index + 1,
                        CreatedBy = organizerId
                    })
                    .ToList()
            };

            return new PreparedMeeting(meeting, series);
        }

        private static DateTime Min(DateTime a, DateTime b) => a <= b ? a : b;

        private sealed record PreparedMeeting(Meeting Meeting, PreparedSeries? Series = null);

        private sealed record PreparedSeries(string Rule, List<DateTime> Starts, DateTime CreatedAt);

        // BR-MTG-04: ném 409 MEETING_WARNINGS kèm danh sách nếu có cảnh báo.
        // busyScope: chỉ kiểm tra "đang bận" cho những người này (thêm người); bỏ trống = mọi người tham dự
        private async Task EnsureNoWarningsAsync(Meeting meeting, int? excludeMeetingId, IReadOnlyCollection<int>? busyScope = null)
        {
            var warnings = await BuildWarningsAsync(meeting, excludeMeetingId, busyScope);
            if (warnings.Count > 0)
            {
                throw new AppException(ErrorCodes.MeetingWarnings, extensions: new Dictionary<string, object?> { ["warnings"] = warnings });
            }
        }

        // Chỉ người đã xác nhận tham gia mới giữ lịch cá nhân; lời mời Pending không chặn lời mời khác.
        private async Task<List<MeetingWarningDTO>> BuildBusyAsync(Meeting meeting, int? excludeMeetingId, IReadOnlyCollection<int>? scope)
        {
            if (meeting.IsRoomBooking && meeting.Participants.All(p => p.UserId == meeting.OrganizerId))
            {
                return new List<MeetingWarningDTO>();
            }

            var ids = meeting.Participants
                .Where(p => p.Response == ParticipantResponse.Accepted && (scope == null || scope.Contains(p.UserId)))
                .Select(p => p.UserId).ToList();
            var busy = await _meetingRepository.FindBusyParticipantsAsync(ids, meeting.StartTime, meeting.EndTime, excludeMeetingId);
            return await ToBusyWarningsAsync(busy);
        }

        private async Task<List<MeetingWarningDTO>> ToBusyWarningsAsync(IReadOnlyCollection<BusyParticipant> busy)
        {
            if (busy.Count == 0)
            {
                return new List<MeetingWarningDTO>();
            }

            var names = (await _meetingRepository.GetUsersByIdsAsync(busy.Select(b => b.UserId).ToList())).ToDictionary(u => u.Id);
            return busy.Select(b => new MeetingWarningDTO
            {
                Code = MeetingWarningCodes.ParticipantBusy,
                UserId = b.UserId,
                FullName = names.TryGetValue(b.UserId, out var user) ? DisplayName(user) : null,
                ConflictStart = b.ConflictStart,
                ConflictEnd = b.ConflictEnd
            }).ToList();
        }

        // BR-MTG-04a (chặn cứng từ 13/10/2026): một người không tham dự hai cuộc họp giao nhau về thời gian. Khác cảnh báo mềm, không bỏ qua được bằng ignoreWarnings.
        // Chỉ gọi khi cuộc họp giữ lịch (Đã lên lịch hoặc đang gửi lời mời từ Nháp); Nháp không giữ lịch nên không bị chặn.
        // scope: chỉ kiểm tra những người này (thêm người); bỏ trống = mọi người tham dự
        private async Task EnsureAvailableAsync(Meeting meeting, int? excludeMeetingId, IReadOnlyCollection<int>? scope = null)
        {
            var busy = await BuildBusyAsync(meeting, excludeMeetingId, scope);
            if (busy.Count > 0)
            {
                throw new AppException(ErrorCodes.ParticipantBusy, extensions: new Dictionary<string, object?> { ["warnings"] = busy });
            }
        }

        // BR-MTG-04: (a) PARTICIPANT_BUSY – người tham dự (phản hồi ≠ Declined) đang có cuộc họp khác Scheduled/InProgress giao nhau;
        // (b) CAPACITY_EXCEEDED – có phòng và số người tham dự (phản hồi ≠ Declined) lớn hơn sức chứa
        private async Task<List<MeetingWarningDTO>> BuildWarningsAsync(Meeting meeting, int? excludeMeetingId, IReadOnlyCollection<int>? busyScope = null)
        {
            if (meeting.IsRoomBooking && meeting.Participants.All(p => p.UserId == meeting.OrganizerId))
            {
                return new List<MeetingWarningDTO>();
            }
            var warnings = new List<MeetingWarningDTO>();
            var attending = meeting.Participants.Where(p => p.Response != ParticipantResponse.Declined).ToList();

            warnings.AddRange(await BuildBusyAsync(meeting, excludeMeetingId, busyScope));

            if (meeting.RoomId is int roomId)
            {
                var room = await _meetingRepository.GetRoomAsync(roomId);
                if (room != null && attending.Count > room.Capacity)
                {
                    warnings.Add(new MeetingWarningDTO
                    {
                        Code = MeetingWarningCodes.CapacityExceeded,
                        Capacity = room.Capacity,
                        ParticipantCount = attending.Count
                    });
                }
            }

            return warnings;
        }

        // FR-MTG-07, 15, 21. scope (BR-MTG-13): This chỉ sửa buổi được chọn, Following sửa cả các buổi sau của chuỗi
        public async Task<MeetingGetResult> UpdateAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, UpdateMeetingRequestDTO request, SeriesScope scope = SeriesScope.This)
        {
            var meeting = await LoadForManageAsync(id, userId, isAdmin, organizerOnly: false);
            // BR-MTG-05
            if (meeting.Status is not (MeetingStatus.Draft or MeetingStatus.Scheduled))
            {
                throw new AppException(ErrorCodes.MeetingNotEditable);
            }
            EnsureRowVersion(meeting, expectedRowVersion);
            if (scope == SeriesScope.Following && meeting.SeriesId != null)
            {
                return await UpdateFollowingAsync(meeting, userId, isAdmin, request);
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var start = request.StartTime!.Value.UtcDateTime;
            var end = request.EndTime!.Value.UtcDateTime;
            var type = request.Type!.Value;
            var chairId = request.ChairId!.Value;
            if (meeting.IsRoomBooking)
            {
                if (meeting.StartTime <= now)
                {
                    throw new AppException(ErrorCodes.MeetingNotEditable, "Chỉ sửa được lượt đặt chưa bắt đầu");
                }
                ValidateBookingOptions(type, false, false, chairId != meeting.OrganizerId,
                    request.SecretaryId, request.ProjectId, 0);
                await ValidateBookingCapacityAsync(request.RoomId, request.ExpectedAttendees);
                request.GuestsCanInviteOthers = false;
                meeting.ExpectedAttendees = request.ExpectedAttendees;
            }
            var timeChanged = start != meeting.StartTime || end != meeting.EndTime;
            var roomChanged = request.RoomId != meeting.RoomId;
            // BR-MTG-06: đổi bất kỳ trường nào trong danh sách thì báo MEETING_UPDATED (phải so sánh trước khi gán giá trị mới)
            var detailsChanged = timeChanged || roomChanged
                || meeting.Title != request.Title
                || meeting.Description != request.Description
                || meeting.Type != type
                || meeting.OnlineLink != request.OnlineLink
                || meeting.ChairId != chairId
                || meeting.SecretaryId != request.SecretaryId
                || meeting.ProjectId != request.ProjectId
                || meeting.IsPrivate != request.IsPrivate
                || meeting.GuestsCanInviteOthers != request.GuestsCanInviteOthers;
            var previousParticipantIds = meeting.Participants.Select(p => p.UserId).ToHashSet();

            // BR-MTG-01: giới hạn "từ bây giờ" chỉ áp dụng khi đổi thời gian, để sửa tiêu đề của cuộc họp đã quá giờ vẫn được
            ValidateTime(start, end, now, checkWindow: meeting.Status == MeetingStatus.Scheduled && timeChanged);
            ValidateTypeAndLink(type, request.RoomId, request.OnlineLink);
            // BR-ROOM-02: phòng ngừng hoạt động không được chọn khi đổi phòng hoặc dời lịch
            if (roomChanged || timeChanged)
            {
                await ValidateRoomAsync(request.RoomId);
            }
            // FR-MTG-23: chỉ kiểm tra khi gắn dự án mới hoặc đổi dự án; dự án bị lưu trữ sau khi đã gắn thì cuộc họp vẫn hoạt động bình thường
            if (request.ProjectId != meeting.ProjectId)
            {
                await ValidateProjectAsync(request.ProjectId, userId, isAdmin);
            }
            await ApplyKeyPeopleAsync(meeting, chairId, request.SecretaryId, userId, now);

            if (meeting.Participants.Count > MaxParticipants)
            {
                throw new AppException(ErrorCodes.TooManyParticipants);
            }

            // BR-MTG-06: đổi ngày/giờ thì mọi người tham dự (trừ người tổ chức) phải phản hồi lại
            if (timeChanged)
            {
                foreach (var participant in meeting.Participants.Where(p => p.UserId != meeting.OrganizerId))
                {
                    participant.Response = ParticipantResponse.Pending;
                    participant.ResponseComment = null;
                    participant.RespondedAt = null;
                }
            }

            meeting.Title = request.Title;
            meeting.Description = request.Description;
            meeting.StartTime = start;
            meeting.EndTime = end;
            meeting.Type = type;
            meeting.RoomId = request.RoomId;
            meeting.OnlineLink = request.OnlineLink;
            meeting.ProjectId = request.ProjectId;
            meeting.IsPrivate = request.IsPrivate;
            meeting.GuestsCanInviteOthers = request.GuestsCanInviteOthers;

            // BR-MTG-02: Nháp không giữ phòng; chỉ cần kiểm tra và khóa khi cuộc họp đã lên lịch và phòng hoặc giờ đổi
            var roomToLock = meeting.Status == MeetingStatus.Scheduled && (roomChanged || timeChanged) ? request.RoomId : null;
            // BR-MTG-04: cảnh báo mềm khi cuộc họp giữ lịch và đổi thời gian, phòng hoặc có người mới (do đổi chủ trì / thư ký).
            // Đổi giờ thì mọi người phải rảnh lại; chỉ đổi phòng hoặc thêm người thì chỉ người mới cần kiểm tra "đang bận"
            var addedIds = meeting.Participants.Select(p => p.UserId).Where(p => !previousParticipantIds.Contains(p)).ToList();
            var checkWarnings = meeting.Status == MeetingStatus.Scheduled && !request.IgnoreWarnings
                && (timeChanged || roomChanged || addedIds.Count > 0);
            try
            {
                await _meetingRepository.RunWithRoomLockAsync(roomToLock, async () =>
                {
                    if (meeting.IsRoomBooking)
                    {
                        await ValidateBookingCapacityAsync(meeting.RoomId, Math.Max(meeting.ExpectedAttendees ?? 0, meeting.Participants.Select(p => p.UserId).Distinct().Count()));
                    }
                    if (roomToLock is int roomId && await _meetingRepository.HasRoomConflictAsync(roomId, start, end, meeting.Id))
                    {
                        throw await BuildRoomConflictAsync(start, end, Math.Max(meeting.ExpectedAttendees ?? 0, meeting.Participants.Count));
                    }

                    if (meeting.Status == MeetingStatus.Scheduled && (timeChanged || addedIds.Count > 0))
                    {
                        await EnsureAvailableAsync(meeting, meeting.Id, timeChanged ? null : addedIds);
                    }
                    if (checkWarnings)
                    {
                        await EnsureNoWarningsAsync(meeting, meeting.Id, timeChanged ? null : addedIds);
                    }

                    await _meetingRepository.SaveChangesAsync();
                    return meeting.Id;
                });
            }
            catch (ConcurrencyConflictException)
            {
                throw new AppException(ErrorCodes.ConcurrencyConflict);
            }

            await LogAsync(ActivityActions.MeetingUpdated, meeting, userId, isAdmin, $"Sửa cuộc họp \"{meeting.Title}\" (lúc {FormatTime(meeting.StartTime)})");

            // BR-MTG-06, BR-MTG-07: Nháp không gửi thông báo; người mới vào do đổi chủ trì / thư ký nhận lời mời thay vì thông báo sửa
            if (meeting.Status == MeetingStatus.Scheduled)
            {
                var participantIds = meeting.Participants.Select(p => p.UserId).ToList();
                await NotifyInvitedAsync(meeting, participantIds.Where(p => !previousParticipantIds.Contains(p)), userId);
                if (detailsChanged)
                {
                    await NotifyAsync(NotificationTypes.MeetingUpdated, participantIds.Where(previousParticipantIds.Contains), userId, meeting,
                        $"Cuộc họp được cập nhật: {meeting.Title}",
                        $"Cuộc họp \"{meeting.Title}\" vừa được cập nhật. Thời gian: {FormatTime(meeting.StartTime)}.");
                }
            }

            return await GetAsync(id, userId, isAdmin);
        }

        // FR-MTG-16: ai xem được cuộc họp thì tải được .ics. Cuộc họp thuộc chuỗi thì xuất cả chuỗi (RRULE, EXDATE, ngoại lệ)
        public async Task<string> ExportIcsAsync(int id, int userId, bool isAdmin)
        {
            var meeting = await _meetingRepository.GetByIdAsync(id);
            if (meeting == null || !CanView(meeting, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.NotFound);
            }

            if (meeting.SeriesId is int seriesId)
            {
                var all = await _meetingRepository.GetTrackedSeriesMeetingsAsync(seriesId);
                meeting.Series ??= all.FirstOrDefault()?.Series;
                return MeetingIcs.Build(meeting, all);
            }
            return MeetingIcs.Build(meeting, Array.Empty<Meeting>());
        }

        // BR-MTG-13: buổi được chọn và các buổi sau nó còn ở trạng thái Đã lên lịch
        private async Task<List<Meeting>> GetFollowingOccurrencesAsync(Meeting selected)
        {
            if (selected.SeriesId == null)
            {
                return new List<Meeting> { selected };
            }

            var all = await _meetingRepository.GetTrackedSeriesMeetingsAsync(selected.SeriesId.Value);
            return all
                .Where(m => m.Id == selected.Id || (m.StartTime > selected.StartTime && m.Status == MeetingStatus.Scheduled))
                .OrderBy(m => m.StartTime)
                .ToList();
        }

        // FR-MTG-15, BR-MTG-13: sửa buổi được chọn và các buổi sau. Đổi giờ thì mỗi buổi dịch cùng một độ lệch giờ bắt đầu và dùng thời lượng mới.
        // Mọi kiểm tra chạy xong trước khi gán giá trị nên một buổi vi phạm thì không buổi nào thay đổi
        private async Task<MeetingGetResult> UpdateFollowingAsync(Meeting selected, int userId, bool isAdmin, UpdateMeetingRequestDTO request)
        {
            if (selected.Status != MeetingStatus.Scheduled)
            {
                throw new AppException(ErrorCodes.MeetingNotEditable);
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var start = request.StartTime!.Value.UtcDateTime;
            var end = request.EndTime!.Value.UtcDateTime;
            var type = request.Type!.Value;
            var chairId = request.ChairId!.Value;
            var delta = start - selected.StartTime;
            var duration = end - start;
            var timeChanged = delta != TimeSpan.Zero || duration != selected.EndTime - selected.StartTime;
            var roomChanged = request.RoomId != selected.RoomId;
            var detailsChanged = timeChanged || roomChanged
                || selected.Title != request.Title
                || selected.Description != request.Description
                || selected.Type != type
                || selected.OnlineLink != request.OnlineLink
                || selected.ChairId != chairId
                || selected.SecretaryId != request.SecretaryId
                || selected.ProjectId != request.ProjectId
                || selected.IsPrivate != request.IsPrivate
                || selected.GuestsCanInviteOthers != request.GuestsCanInviteOthers;
            var previousParticipantIds = selected.Participants.Select(p => p.UserId).ToHashSet();

            var targets = await GetFollowingOccurrencesAsync(selected);
            var newTimes = targets.ToDictionary(m => m.Id, m => m.Id == selected.Id ? (start, end) : (m.StartTime + delta, m.StartTime + delta + duration));
            foreach (var target in targets)
            {
                var (targetStart, targetEnd) = newTimes[target.Id];
                ValidateTime(targetStart, targetEnd, now, checkWindow: timeChanged);
            }
            // Thời lượng mới dài hơn khoảng cách giữa hai buổi thì các buổi chồng lên nhau
            for (var index = 1; index < targets.Count; index++)
            {
                if (newTimes[targets[index - 1].Id].Item2 > newTimes[targets[index].Id].Item1)
                {
                    throw new AppException(ErrorCodes.ValidationError, "Thời lượng mới làm các buổi của chuỗi chồng lên nhau");
                }
            }
            ValidateTypeAndLink(type, request.RoomId, request.OnlineLink);
            if (roomChanged || timeChanged)
            {
                await ValidateRoomAsync(request.RoomId);
            }
            if (request.ProjectId != selected.ProjectId)
            {
                await ValidateProjectAsync(request.ProjectId, userId, isAdmin);
            }
            foreach (var target in targets)
            {
                await ApplyKeyPeopleAsync(target, chairId, request.SecretaryId, userId, now);
                if (target.Participants.Count > MaxParticipants)
                {
                    throw new AppException(ErrorCodes.TooManyParticipants);
                }
            }

            var roomToLock = roomChanged || timeChanged ? request.RoomId : null;
            var addedIds = selected.Participants.Select(p => p.UserId).Where(p => !previousParticipantIds.Contains(p)).ToList();
            var checkWarnings = !request.IgnoreWarnings && (timeChanged || roomChanged || addedIds.Count > 0);
            try
            {
                await _meetingRepository.RunWithRoomLockAsync(roomToLock, async () =>
                {
                    if (roomToLock is int roomId)
                    {
                        var excluded = targets.Select(m => m.Id).ToList();
                        var conflicts = new List<DateTime>();
                        foreach (var target in targets)
                        {
                            var (targetStart, targetEnd) = newTimes[target.Id];
                            if (await _meetingRepository.HasRoomConflictAsync(roomId, targetStart, targetEnd, excluded))
                            {
                                conflicts.Add(targetStart);
                            }
                        }
                        if (conflicts.Count > 0)
                        {
                            var conflictException = await BuildRoomConflictAsync(conflicts[0], conflicts[0] + duration, selected.Participants.Count);
                            conflictException.Extensions["conflictDates"] = conflicts.Select(c => (c + VietnamOffset).ToString("yyyy-MM-dd")).ToList();
                            throw conflictException;
                        }
                    }

                    if (timeChanged || addedIds.Count > 0)
                    {
                        foreach (var target in targets)
                        {
                            var (targetStart, targetEnd) = newTimes[target.Id];
                            var busyProbe = new Meeting
                            {
                                Id = target.Id,
                                StartTime = targetStart,
                                EndTime = targetEnd,
                                Status = target.Status,
                                Participants = target.Participants
                            };
                            await EnsureAvailableAsync(busyProbe, target.Id, timeChanged ? null : addedIds);
                        }
                    }

                    if (checkWarnings)
                    {
                        var warnings = new List<MeetingWarningDTO>();
                        foreach (var target in targets)
                        {
                            // Cảnh báo tính theo giờ mới của từng buổi
                            var (targetStart, targetEnd) = newTimes[target.Id];
                            var probe = new Meeting
                            {
                                Id = target.Id,
                                StartTime = targetStart,
                                EndTime = targetEnd,
                                RoomId = request.RoomId,
                                Participants = target.Participants
                            };
                            foreach (var warning in await BuildWarningsAsync(probe, target.Id, timeChanged ? null : addedIds))
                            {
                                if (!warnings.Any(w => w.Code == warning.Code && w.UserId == warning.UserId))
                                {
                                    warnings.Add(warning);
                                }
                            }
                        }
                        if (warnings.Count > 0)
                        {
                            throw new AppException(ErrorCodes.MeetingWarnings, extensions: new Dictionary<string, object?> { ["warnings"] = warnings });
                        }
                    }

                    foreach (var target in targets)
                    {
                        var (targetStart, targetEnd) = newTimes[target.Id];
                        if (timeChanged)
                        {
                            foreach (var participant in target.Participants.Where(p => p.UserId != target.OrganizerId))
                            {
                                participant.Response = ParticipantResponse.Pending;
                                participant.ResponseComment = null;
                                participant.RespondedAt = null;
                            }
                        }
                        target.Title = request.Title;
                        target.Description = request.Description;
                        target.StartTime = targetStart;
                        target.EndTime = targetEnd;
                        target.Type = type;
                        target.RoomId = request.RoomId;
                        target.OnlineLink = request.OnlineLink;
                        target.ProjectId = request.ProjectId;
                        target.IsPrivate = request.IsPrivate;
                        target.GuestsCanInviteOthers = request.GuestsCanInviteOthers;
                    }
                    await _meetingRepository.SaveChangesAsync();
                    return selected.Id;
                });
            }
            catch (ConcurrencyConflictException)
            {
                throw new AppException(ErrorCodes.ConcurrencyConflict);
            }

            // Một thông báo cho cả chuỗi, không phải mỗi buổi một thông báo
            var participantIds = selected.Participants.Select(p => p.UserId).ToList();
            await NotifyInvitedAsync(selected, participantIds.Where(p => !previousParticipantIds.Contains(p)), userId);
            if (detailsChanged)
            {
                await NotifyAsync(NotificationTypes.MeetingUpdated, participantIds.Where(previousParticipantIds.Contains), userId, selected,
                    $"Chuỗi cuộc họp được cập nhật: {selected.Title}",
                    $"{targets.Count} buổi của \"{selected.Title}\" từ {FormatTime(selected.StartTime)} vừa được cập nhật.");
            }

            return await GetAsync(selected.Id, userId, isAdmin);
        }

        // FR-MTG-15, BR-MTG-13: hủy buổi được chọn và các buổi sau; trả phòng cho tất cả
        private async Task<MeetingGetResult> CancelFollowingAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, CancelMeetingRequestDTO request)
        {
            var selected = await LoadForManageAsync(id, userId, isAdmin, organizerOnly: false);
            if (selected.Status != MeetingStatus.Scheduled)
            {
                throw InvalidTransition(selected.Status, MeetingStatus.Cancelled);
            }
            EnsureRowVersion(selected, expectedRowVersion);

            var targets = await GetFollowingOccurrencesAsync(selected);
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            foreach (var target in targets)
            {
                target.Status = MeetingStatus.Cancelled;
                target.CancelReason = request.Reason;
                target.CancelledAt = now;
                target.CancelledBy = userId;
            }
            try
            {
                await _meetingRepository.SaveChangesAsync();
            }
            catch (ConcurrencyConflictException)
            {
                throw new AppException(ErrorCodes.ConcurrencyConflict);
            }

            await LogAsync(ActivityActions.MeetingCancelled, selected, userId, isAdmin,
                $"Hủy {targets.Count} buổi của \"{selected.Title}\" từ {FormatTime(selected.StartTime)}" + (string.IsNullOrWhiteSpace(request.Reason) ? "" : $". Lý do: {request.Reason}"));
            var reason = string.IsNullOrWhiteSpace(request.Reason) ? string.Empty : $" Lý do: {request.Reason}";
            var recipients = targets.SelectMany(m => m.Participants.Select(p => p.UserId)).Distinct();
            await NotifyAsync(NotificationTypes.MeetingCancelled, recipients, userId, selected,
                $"Chuỗi cuộc họp bị hủy: {selected.Title}",
                $"{targets.Count} buổi của \"{selected.Title}\" từ {FormatTime(selected.StartTime)} đã bị hủy.{reason}");

            return await GetAsync(id, userId, isAdmin);
        }

        // FR-MTG-13, BR-MTG-11: chỉ chủ trì hoặc thư ký (Admin và người tổ chức không kiêm hai vai trò này thì không), chỉ khi Đang họp.
        // Kiểm tra hết rồi mới ghi nên một người sai thì không ai bị đổi. Không cần If-Match (dữ liệu con)
        public async Task<List<MeetingParticipantDTO>> UpdateAttendanceAsync(int id, int userId, bool isAdmin, UpdateAttendanceRequestDTO request)
        {
            var meeting = await _meetingRepository.GetTrackedByIdAsync(id);
            if (meeting == null || !CanView(meeting, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.NotFound);
            }
            if (meeting.IsRoomBooking) { throw new AppException(ErrorCodes.MeetingNotEditable); }

            if (meeting.ChairId != userId && meeting.SecretaryId != userId)
            {
                throw new AppException(ErrorCodes.Forbidden);
            }
            if (meeting.Status != MeetingStatus.InProgress)
            {
                throw new AppException(ErrorCodes.MeetingNotEditable);
            }

            var items = request.Items;
            if (items.Select(i => i.UserId).Distinct().Count() != items.Count)
            {
                throw new AppException(ErrorCodes.ValidationError, "Mỗi người chỉ điểm danh một lần trong một yêu cầu");
            }
            var participants = meeting.Participants.ToDictionary(p => p.UserId);
            if (items.Any(i => !participants.ContainsKey(i.UserId)))
            {
                throw new AppException(ErrorCodes.ValidationError, "Chỉ điểm danh được người tham dự cuộc họp");
            }

            foreach (var item in items)
            {
                participants[item.UserId].Attendance = item.Attendance!.Value;
            }
            await _meetingRepository.SaveChangesAsync();

            return (await GetAsync(id, userId, isAdmin)).Meeting.Participants;
        }

        // FR-MTG-20, BR-MTG-20: ai xem được cuộc họp thì xem được agenda
        public async Task<List<MeetingAgendaItemDTO>> GetAgendaItemsAsync(int id, int userId, bool isAdmin)
        {
            return (await GetAsync(id, userId, isAdmin)).Meeting.AgendaItems;
        }

        // FR-MTG-20: người tổ chức, chủ trì, thư ký và Admin thêm vào cuối danh sách khi Nháp, Đã lên lịch hoặc Đang họp.
        // Không cần If-Match (dữ liệu con)
        public async Task<MeetingAgendaItemDTO> AddAgendaItemAsync(int id, int userId, bool isAdmin, MeetingAgendaItemInputDTO request)
        {
            var meeting = await LoadForAgendaEditAsync(id, userId, isAdmin);
            ValidatePresenter(meeting, request.PresenterId);

            var item = new MeetingAgendaItem
            {
                MeetingId = meeting.Id,
                Title = request.Title,
                PresenterId = request.PresenterId,
                SortOrder = meeting.AgendaItems.Count == 0 ? 1 : meeting.AgendaItems.Max(a => a.SortOrder) + 1,
                CreatedBy = userId
            };
            meeting.AgendaItems.Add(item);
            await _meetingRepository.SaveChangesAsync();

            return await ReadAgendaItemAsync(id, item.Id);
        }

        // FR-MTG-20: sửa tiêu đề, người trình bày, vị trí; đánh dấu "Đã thảo luận" chỉ do chủ trì hoặc thư ký khi đang họp
        public async Task<MeetingAgendaItemDTO> UpdateAgendaItemAsync(int id, int itemId, int userId, bool isAdmin, UpdateAgendaItemRequestDTO request)
        {
            var meeting = await LoadForAgendaEditAsync(id, userId, isAdmin);
            var item = meeting.AgendaItems.FirstOrDefault(a => a.Id == itemId)
                ?? throw new AppException(ErrorCodes.NotFound);

            if (request.IsDiscussed is bool isDiscussed && isDiscussed != item.IsDiscussed)
            {
                if (meeting.ChairId != userId && meeting.SecretaryId != userId)
                {
                    throw new AppException(ErrorCodes.Forbidden);
                }
                if (meeting.Status != MeetingStatus.InProgress)
                {
                    throw new AppException(ErrorCodes.MeetingNotEditable);
                }
            }
            if (request.SortOrder is double sortOrder && !double.IsFinite(sortOrder))
            {
                throw new AppException(ErrorCodes.ValidationError, "Thứ tự không hợp lệ");
            }
            ValidatePresenter(meeting, request.PresenterId);

            item.Title = request.Title;
            item.PresenterId = request.PresenterId;
            item.SortOrder = request.SortOrder ?? item.SortOrder;
            item.IsDiscussed = request.IsDiscussed ?? item.IsDiscussed;
            await _meetingRepository.SaveChangesAsync();

            return await ReadAgendaItemAsync(id, itemId);
        }

        // FR-MTG-20
        public async Task DeleteAgendaItemAsync(int id, int itemId, int userId, bool isAdmin)
        {
            var meeting = await LoadForAgendaEditAsync(id, userId, isAdmin);
            var item = meeting.AgendaItems.FirstOrDefault(a => a.Id == itemId)
                ?? throw new AppException(ErrorCodes.NotFound);

            _meetingRepository.RemoveAgendaItem(item);
            await _meetingRepository.SaveChangesAsync();
        }

        // 404 → 403 (người tổ chức, chủ trì, thư ký, Admin) → 409 (Nháp, Đã lên lịch, Đang họp; Đã kết thúc và Đã hủy chỉ đọc)
        private async Task<Meeting> LoadForAgendaEditAsync(int id, int userId, bool isAdmin)
        {
            var meeting = await _meetingRepository.GetTrackedByIdAsync(id);
            if (meeting == null || !CanView(meeting, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.NotFound);
            }
            if (meeting.IsRoomBooking) { throw new AppException(ErrorCodes.MeetingNotEditable); }

            if (!isAdmin && meeting.OrganizerId != userId && meeting.ChairId != userId && meeting.SecretaryId != userId)
            {
                throw new AppException(ErrorCodes.Forbidden);
            }
            if (meeting.Status is not (MeetingStatus.Draft or MeetingStatus.Scheduled or MeetingStatus.InProgress))
            {
                throw new AppException(ErrorCodes.MeetingNotEditable);
            }

            return meeting;
        }

        // BR-MTG-20: người trình bày phải là người tham dự
        private static void ValidatePresenter(Meeting meeting, int? presenterId)
        {
            if (presenterId is int id && meeting.Participants.All(p => p.UserId != id))
            {
                throw new AppException(ErrorCodes.ValidationError, "Người trình bày phải là người tham dự cuộc họp");
            }
        }

        // Đọc lại một mục kèm tên người trình bày sau khi lưu
        private async Task<MeetingAgendaItemDTO> ReadAgendaItemAsync(int meetingId, int itemId)
        {
            var meeting = await _meetingRepository.GetByIdAsync(meetingId)
                ?? throw new AppException(ErrorCodes.NotFound);
            var item = meeting.AgendaItems.First(a => a.Id == itemId);
            return new MeetingAgendaItemDTO
            {
                Id = item.Id,
                SortOrder = item.SortOrder,
                Title = item.Title,
                PresenterId = item.PresenterId,
                PresenterName = item.Presenter == null ? null : DisplayName(item.Presenter),
                IsDiscussed = item.IsDiscussed
            };
        }

        // FR-MTG-02, 09, 22. Người tổ chức, chủ trì, Admin mời tự do; thư ký và người tham dự khác chỉ khi bật "cho mời thêm"
        // (phản hồi ≠ Declined) và chỉ được thêm người không bắt buộc (BR-MTG-17). Người đã có trong danh sách được bỏ qua.
        // Không cần If-Match (dữ liệu con)
        public async Task<List<MeetingParticipantDTO>> AddParticipantsAsync(int id, int userId, bool isAdmin, AddMeetingParticipantsRequestDTO request)
        {
            if (request.UserIds.Count == 0 && request.DepartmentIds.Count == 0)
            {
                throw new AppException(ErrorCodes.ValidationError, "Vui lòng chọn người hoặc phòng ban cần mời");
            }

            var meeting = await _meetingRepository.GetTrackedByIdAsync(id);
            if (meeting == null || !CanView(meeting, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.NotFound);
            }
            if (meeting.IsRoomBooking) { throw new AppException(ErrorCodes.MeetingNotEditable); }


            var isHost = isAdmin || meeting.OrganizerId == userId || meeting.ChairId == userId;
            if (!isHost)
            {
                var self = meeting.Participants.FirstOrDefault(p => p.UserId == userId);
                if (self == null || !meeting.GuestsCanInviteOthers || self.Response == ParticipantResponse.Declined)
                {
                    throw new AppException(ErrorCodes.Forbidden);
                }
            }
            // BR-MTG-05
            if (meeting.Status is not (MeetingStatus.Draft or MeetingStatus.Scheduled or MeetingStatus.InProgress))
            {
                throw new AppException(ErrorCodes.MeetingNotEditable);
            }
            if (!isHost && request.IsRequired)
            {
                throw new AppException(ErrorCodes.ValidationError, "Người tham dự mời thêm chỉ được chọn người không bắt buộc");
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var userIds = request.UserIds.Distinct().ToList();
            if (userIds.Count > 0)
            {
                var users = (await _meetingRepository.GetUsersByIdsAsync(userIds)).ToDictionary(u => u.Id);
                if (userIds.Any(userIdToAdd => !users.ContainsKey(userIdToAdd)))
                {
                    throw new AppException(ErrorCodes.ValidationError, "Người dùng không tồn tại");
                }
                var inactiveIds = users.Values.Where(u => !u.IsActive).Select(u => u.Id).OrderBy(inactiveId => inactiveId).ToArray();
                if (inactiveIds.Length > 0)
                {
                    throw new AppException(ErrorCodes.UserInactive, extensions: new Dictionary<string, object?> { ["userIds"] = inactiveIds });
                }
            }

            var departmentIds = request.DepartmentIds.Distinct().ToList();
            if (departmentIds.Count > 0)
            {
                var existingDepartmentIds = await _meetingRepository.GetExistingDepartmentIdsAsync(departmentIds);
                if (existingDepartmentIds.Count != departmentIds.Count)
                {
                    throw new AppException(ErrorCodes.ValidationError, "Phòng ban không tồn tại");
                }

                userIds.AddRange(await _meetingRepository.GetActiveDepartmentMemberIdsAsync(departmentIds));
            }

            var existingIds = meeting.Participants.Select(p => p.UserId).ToHashSet();
            var newIds = userIds.Distinct().Where(newId => !existingIds.Contains(newId)).ToList();
            if (existingIds.Count + newIds.Count > MaxParticipants)
            {
                throw new AppException(ErrorCodes.TooManyParticipants);
            }

            foreach (var newId in newIds)
            {
                meeting.Participants.Add(new MeetingParticipant
                {
                    MeetingId = meeting.Id,
                    UserId = newId,
                    IsRequired = request.IsRequired,
                    InvitedBy = userId,
                    InvitedAt = now
                });
            }
            if (newIds.Count > 0)
            {
                // BR-MTG-04: cuộc họp đang giữ lịch thì kiểm tra người mới có đang bận và phòng còn đủ chỗ không
                if (meeting.Status != MeetingStatus.Draft)
                {
                    await EnsureAvailableAsync(meeting, meeting.Id, newIds);
                }
                if (meeting.Status != MeetingStatus.Draft && !request.IgnoreWarnings)
                {
                    await EnsureNoWarningsAsync(meeting, meeting.Id, newIds);
                }

                await _meetingRepository.SaveChangesAsync();

                // Nháp chưa gửi lời mời cho ai (FR-MTG-02)
                if (meeting.Status != MeetingStatus.Draft)
                {
                    await NotifyInvitedAsync(meeting, newIds, userId);
                    if (!isHost)
                    {
                        // BR-MTG-17
                        var inviter = (await _meetingRepository.GetUsersByIdsAsync(new List<int> { userId })).FirstOrDefault();
                        await NotifyAsync(NotificationTypes.MeetingGuestAdded, new[] { meeting.OrganizerId }, userId, meeting,
                            $"Có người được mời thêm: {meeting.Title}",
                            $"{(inviter == null ? "Một người tham dự" : DisplayName(inviter))} đã mời thêm {newIds.Count} người vào cuộc họp \"{meeting.Title}\".");
                    }
                }
            }

            return (await GetAsync(id, userId, isAdmin)).Meeting.Participants;
        }

        // FR-MTG-09, BR-MTG-05, BR-MTG-15: chỉ người tổ chức, chủ trì, Admin xóa người, khi Nháp hoặc Đã lên lịch;
        // không xóa được người tổ chức, chủ trì, thư ký. Người bị xóa làm người trình bày thì mục agenda đó bỏ trống người trình bày (phán đoán).
        public async Task RemoveParticipantAsync(int id, int userId, bool isAdmin, int participantUserId)
        {
            var meeting = await LoadForManageAsync(id, userId, isAdmin, organizerOnly: false);
            if (meeting.Status is not (MeetingStatus.Draft or MeetingStatus.Scheduled))
            {
                throw new AppException(ErrorCodes.MeetingNotEditable);
            }
            if (participantUserId == meeting.OrganizerId || participantUserId == meeting.ChairId || participantUserId == meeting.SecretaryId)
            {
                throw new AppException(ErrorCodes.CannotRemoveKeyParticipant);
            }

            var participant = meeting.Participants.FirstOrDefault(p => p.UserId == participantUserId)
                ?? throw new AppException(ErrorCodes.NotFound);

            foreach (var item in meeting.AgendaItems.Where(a => a.PresenterId == participantUserId))
            {
                item.PresenterId = null;
            }
            _meetingRepository.RemoveParticipant(participant);
            await _meetingRepository.SaveChangesAsync();

            // Nháp chưa gửi lời mời nên người bị xóa không cần biết
            if (meeting.Status == MeetingStatus.Scheduled)
            {
                await NotifyAsync(NotificationTypes.MeetingRemoved, new[] { participantUserId }, userId, meeting,
                    $"Bạn không còn trong cuộc họp: {meeting.Title}",
                    $"Bạn đã được xóa khỏi cuộc họp \"{meeting.Title}\" lúc {FormatTime(meeting.StartTime)}.");
            }
        }

        // FR-MTG-06, BR-MTG-09: người tham dự phản hồi lời mời, đổi được nhiều lần khi Đã lên lịch hoặc Đang họp.
        // Không cần If-Match vì là dữ liệu con (SRS 8.1)
        public async Task RespondAsync(int id, int userId, bool isAdmin, RespondToMeetingRequestDTO request)
        {
            await _meetingRepository.RunWithRoomLockAsync<bool>(null, async () =>
            {
                var response = request.Response!.Value;
                if (response is not (ParticipantResponse.Accepted or ParticipantResponse.Declined))
                {
                    throw new AppException(ErrorCodes.ValidationError, "Vui lòng xác nhận tham gia hoặc từ chối cuộc họp");
                }

                var meeting = await _meetingRepository.GetTrackedByIdAsync(id);
                if (meeting == null || !CanView(meeting, userId, isAdmin))
                {
                    throw new AppException(ErrorCodes.NotFound);
                }
                if (meeting.IsRoomBooking) { throw new AppException(ErrorCodes.MeetingNotEditable); }


                // 3B.1: người tổ chức luôn Accepted và không đổi được; Admin chỉ phản hồi khi chính Admin được mời
                var participant = meeting.Participants.FirstOrDefault(p => p.UserId == userId);
                if (meeting.IsRoomBooking && meeting.EndTime <= _timeProvider.GetUtcNow().UtcDateTime)
                {
                    throw new AppException(ErrorCodes.MeetingClosed);
                }
                if (participant == null || meeting.OrganizerId == userId)
                {
                    throw new AppException(ErrorCodes.Forbidden);
                }
                if (meeting.Status is not (MeetingStatus.Scheduled or MeetingStatus.InProgress) || meeting.EndTime <= _timeProvider.GetUtcNow().UtcDateTime)
                {
                    throw new AppException(ErrorCodes.MeetingClosed);
                }

                // Mọi lần xác nhận tham gia đều kiểm tra lịch đã nhận, kể cả lần đầu trả lời lời mời.
                if (response == ParticipantResponse.Accepted)
                {
                    var busy = await _meetingRepository.FindBusyParticipantsAsync(new List<int> { userId }, meeting.StartTime, meeting.EndTime, meeting.Id);
                    if (busy.Count > 0)
                    {
                        throw new AppException(ErrorCodes.ParticipantBusy, extensions: new Dictionary<string, object?> { ["warnings"] = await ToBusyWarningsAsync(busy) });
                    }
                }

                var previousResponse = participant.Response;
                participant.Response = response;
                participant.ResponseComment = request.Comment;
                participant.RespondedAt = _timeProvider.GetUtcNow().UtcDateTime;
                await _meetingRepository.SaveChangesAsync();

                // BR-MTG-09: chỉ khi người bắt buộc chuyển sang từ chối, không báo lại khi chỉ sửa lời nhắn
                if (response == ParticipantResponse.Declined && previousResponse != ParticipantResponse.Declined && participant.IsRequired)
                {
                    var responder = (await _meetingRepository.GetUsersByIdsAsync(new List<int> { userId })).FirstOrDefault();
                    var name = responder == null ? "Một người tham dự" : DisplayName(responder);
                    var reason = string.IsNullOrWhiteSpace(request.Comment) ? string.Empty : $" Lời nhắn: {request.Comment}";
                    await NotifyAsync(NotificationTypes.MeetingDeclined, new[] { meeting.OrganizerId }, userId, meeting,
                        $"{name} từ chối tham dự: {meeting.Title}",
                        $"{name} đã từ chối cuộc họp \"{meeting.Title}\" lúc {FormatTime(meeting.StartTime)}.{reason}");
                }
                return true;
            });
        }

        // FR-MTG-19, BR-MTG-23: Scheduled → InProgress, sớm nhất 15 phút trước giờ họp; người tổ chức, chủ trì, thư ký (và Admin) được bắt đầu
        public Task<MeetingGetResult> StartAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion)
        {
            return TransitionAsync(id, userId, isAdmin, expectedRowVersion, MeetingStatus.Scheduled, MeetingStatus.InProgress,
                (meeting, now) =>
                {
                    if (now < meeting.StartTime.AddMinutes(-StartEarlyMinutes))
                    {
                        throw new AppException(ErrorCodes.MeetingTooEarly);
                    }

                    meeting.StartedAt = now;
                }, allowSecretary: true);
        }

        // FR-MTG-19, BR-MIN-02: InProgress → Closed, từ đây agenda, biên bản, điểm danh bị khóa
        public Task<MeetingGetResult> CloseAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion)
        {
            return TransitionAsync(id, userId, isAdmin, expectedRowVersion, MeetingStatus.InProgress, MeetingStatus.Closed,
                (meeting, now) => meeting.ClosedAt = now);
        }

        // FR-MTG-19, BR-MIN-03: Closed → InProgress
        public Task<MeetingGetResult> ReopenAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion)
        {
            return TransitionAsync(id, userId, isAdmin, expectedRowVersion, MeetingStatus.Closed, MeetingStatus.InProgress, null);
        }

        // FR-MTG-08, BR-MTG-14: Scheduled → Cancelled, bắt buộc lý do; Cancelled là trạng thái cuối và trả phòng lại
        public Task<MeetingGetResult> CancelAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, CancelMeetingRequestDTO request)
        {
            if (request.Scope == SeriesScope.Following)
            {
                return CancelFollowingAsync(id, userId, isAdmin, expectedRowVersion, request);
            }

            return TransitionAsync(id, userId, isAdmin, expectedRowVersion, MeetingStatus.Scheduled, MeetingStatus.Cancelled,
                (meeting, now) =>
                {
                    meeting.CancelReason = request.Reason;
                    meeting.CancelledAt = now;
                    meeting.CancelledBy = userId;
                });
        }

        // Khung chung cho các chuyển trạng thái ở bảng 6.12 (người tổ chức, chủ trì, Admin): 404 → 403 → 409 trạng thái → 412 phiên bản.
        private async Task<MeetingGetResult> TransitionAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion,
            MeetingStatus from, MeetingStatus to, Action<Meeting, DateTime>? apply, bool allowSecretary = false)
        {
            var meeting = await LoadForManageAsync(id, userId, isAdmin, organizerOnly: false, allowSecretary: allowSecretary);
            if (meeting.IsRoomBooking && (to != MeetingStatus.Cancelled || meeting.StartTime <= _timeProvider.GetUtcNow().UtcDateTime))
            {
                throw new AppException(ErrorCodes.MeetingNotEditable, "Lượt đặt phòng chỉ có thể hủy trước giờ bắt đầu");
            }
            if (meeting.Status != from)
            {
                throw InvalidTransition(meeting.Status, to);
            }
            EnsureRowVersion(meeting, expectedRowVersion);

            await _meetingRepository.RunWithRoomLockAsync(meeting.RoomId, async () =>
            {
                // Bắt đầu họp không bị chặn bởi lịch người dự; trùng lịch được kiểm tra khi xác nhận lời mời.
                if (from == MeetingStatus.Closed && to == MeetingStatus.InProgress)
                {
                    await EnsureAvailableAsync(meeting, meeting.Id);
                }
                apply?.Invoke(meeting, _timeProvider.GetUtcNow().UtcDateTime);
                meeting.Status = to;
                try
                {
                    await _meetingRepository.SaveChangesAsync();
                }
                catch (ConcurrencyConflictException)
                {
                    throw new AppException(ErrorCodes.ConcurrencyConflict);
                }
                return true;
            });

            var (action, verb) = (from, to) switch
            {
                (MeetingStatus.Scheduled, MeetingStatus.InProgress) => (ActivityActions.MeetingStarted, "Bắt đầu"),
                (MeetingStatus.InProgress, MeetingStatus.Closed) => (ActivityActions.MeetingClosed, "Kết thúc"),
                (MeetingStatus.Closed, MeetingStatus.InProgress) => (ActivityActions.MeetingReopened, "Mở lại"),
                _ => (ActivityActions.MeetingCancelled, "Hủy")
            };
            await LogAsync(action, meeting, userId, isAdmin,
                $"{verb} cuộc họp \"{meeting.Title}\"" + (to == MeetingStatus.Cancelled && !string.IsNullOrWhiteSpace(meeting.CancelReason) ? $". Lý do: {meeting.CancelReason}" : ""));

            if (to == MeetingStatus.Cancelled)
            {
                var reason = string.IsNullOrWhiteSpace(meeting.CancelReason) ? string.Empty : $" Lý do: {meeting.CancelReason}";
                await NotifyAsync(NotificationTypes.MeetingCancelled, meeting.Participants.Select(p => p.UserId), userId, meeting,
                    $"Cuộc họp bị hủy: {meeting.Title}",
                    $"Cuộc họp \"{meeting.Title}\" lúc {FormatTime(meeting.StartTime)} đã bị hủy.{reason}");
            }
            else if (to == MeetingStatus.Closed)
            {
                // FR-MTG-19: người đã nhận lời hoặc có mặt
                var attended = meeting.Participants
                    .Where(p => p.Response == ParticipantResponse.Accepted || p.Attendance == Attendance.Present)
                    .Select(p => p.UserId);
                await NotifyAsync(NotificationTypes.MeetingClosed, attended, userId, meeting,
                    $"Cuộc họp đã kết thúc: {meeting.Title}",
                    $"Cuộc họp \"{meeting.Title}\" đã kết thúc.");
            }

            return await GetAsync(id, userId, isAdmin);
        }

        private static AppException InvalidTransition(MeetingStatus from, MeetingStatus to)
        {
            return new AppException(ErrorCodes.InvalidStatusTransition, extensions: new Dictionary<string, object?>
            {
                ["from"] = from.ToString(),
                ["to"] = to.ToString()
            });
        }

        // SRS A1: mọi người dùng ở múi giờ UTC+7
        private static DateTime ToVietnamDate(DateTime utc)
        {
            return utc.AddHours(7).Date;
        }

        // FR-MTG-18, bảng 6.12 (Draft → Scheduled): "Gửi lời mời" kiểm tra như khi tạo ở trạng thái Đã lên lịch.
        public async Task<MeetingGetResult> PublishAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, bool ignoreWarnings = false)
        {
            var meeting = await LoadForManageAsync(id, userId, isAdmin, organizerOnly: false);
            if (meeting.Status != MeetingStatus.Draft)
            {
                throw new AppException(ErrorCodes.InvalidStatusTransition, extensions: new Dictionary<string, object?>
                {
                    ["from"] = meeting.Status.ToString(),
                    ["to"] = nameof(MeetingStatus.Scheduled)
                });
            }
            EnsureRowVersion(meeting, expectedRowVersion);

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            ValidateTime(meeting.StartTime, meeting.EndTime, now, checkWindow: true);
            await ValidateRoomAsync(meeting.RoomId);

            // BR-GEN-03: người đã bị vô hiệu từ lúc lưu nháp không được mời họp
            var participantIds = meeting.Participants.Select(p => p.UserId).ToList();
            var inactiveIds = (await _meetingRepository.GetUsersByIdsAsync(participantIds))
                .Where(u => !u.IsActive).Select(u => u.Id).OrderBy(userId => userId).ToArray();
            if (inactiveIds.Length > 0)
            {
                throw new AppException(ErrorCodes.UserInactive, extensions: new Dictionary<string, object?> { ["userIds"] = inactiveIds });
            }

            var roomToLock = meeting.RoomId;
            try
            {
                await _meetingRepository.RunWithRoomLockAsync(roomToLock, async () =>
                {
                    if (roomToLock is int roomId && await _meetingRepository.HasRoomConflictAsync(roomId, meeting.StartTime, meeting.EndTime, meeting.Id))
                    {
                        throw await BuildRoomConflictAsync(meeting.StartTime, meeting.EndTime, meeting.Participants.Count);
                    }

                    // BR-MTG-04a: người đang bận bị chặn cứng khi gửi lời mời từ Nháp
                    await EnsureAvailableAsync(meeting, excludeMeetingId: meeting.Id);

                    // BR-MTG-04: cảnh báo mềm khi gửi lời mời từ Nháp
                    if (!ignoreWarnings)
                    {
                        await EnsureNoWarningsAsync(meeting, excludeMeetingId: meeting.Id);
                    }

                    meeting.Status = MeetingStatus.Scheduled;
                    await _meetingRepository.SaveChangesAsync();
                    return meeting.Id;
                });
            }
            catch (ConcurrencyConflictException)
            {
                throw new AppException(ErrorCodes.ConcurrencyConflict);
            }

            await LogAsync(ActivityActions.MeetingPublished, meeting, userId, isAdmin,
                $"Gửi lời mời cuộc họp \"{meeting.Title}\" lúc {FormatTime(meeting.StartTime)} tới {meeting.Participants.Count} người");
            await NotifyInvitedAsync(meeting, meeting.Participants.Select(p => p.UserId), userId);

            return await GetAsync(id, userId, isAdmin);
        }

        // FR-MTG-18, BR-MTG-14: chỉ người tổ chức và Admin xóa được, và chỉ khi còn là Nháp (chưa ai được thông báo)
        public async Task DeleteDraftAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion)
        {
            var meeting = await LoadForManageAsync(id, userId, isAdmin, organizerOnly: true);
            if (meeting.Status != MeetingStatus.Draft)
            {
                throw new AppException(ErrorCodes.MeetingNotEditable);
            }
            EnsureRowVersion(meeting, expectedRowVersion);

            _meetingRepository.Remove(meeting);
            try
            {
                await _meetingRepository.SaveChangesAsync();
            }
            catch (ConcurrencyConflictException)
            {
                throw new AppException(ErrorCodes.ConcurrencyConflict);
            }

            await LogAsync(ActivityActions.MeetingDraftDeleted, meeting, userId, isAdmin, $"Xóa cuộc họp nháp \"{meeting.Title}\"");
        }

        // Người không xem được thì 404; xem được nhưng không có quyền thao tác thì 403 (3B.1).
        // organizerOnly: chỉ người tổ chức và Admin (xóa Nháp); ngược lại thêm chủ trì (sửa, gửi lời mời, bắt đầu, kết thúc, hủy...)
        private async Task<Meeting> LoadForManageAsync(int id, int userId, bool isAdmin, bool organizerOnly, bool allowSecretary = false)
        {
            var meeting = await _meetingRepository.GetTrackedByIdAsync(id);
            if (meeting == null || !CanView(meeting, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.NotFound);
            }

            var allowed = isAdmin || meeting.OrganizerId == userId || (!organizerOnly && meeting.ChairId == userId)
                || (allowSecretary && meeting.SecretaryId == userId);
            if (!allowed)
            {
                throw new AppException(ErrorCodes.Forbidden);
            }

            return meeting;
        }

        // SRS 8.1: If-Match không khớp RowVersion hiện tại thì 412
        private static void EnsureRowVersion(Meeting meeting, byte[] expectedRowVersion)
        {
            if (!meeting.RowVersion.SequenceEqual(expectedRowVersion))
            {
                throw new AppException(ErrorCodes.ConcurrencyConflict);
            }
        }

        // BR-MTG-07: chủ trì và thư ký phải đang hoạt động, luôn là người tham dự bắt buộc.
        // Người mới chưa có trong danh sách được thêm (Pending), đã có thì chuyển thành bắt buộc; người cũ vẫn là người tham dự
        private async Task ApplyKeyPeopleAsync(Meeting meeting, int chairId, int? secretaryId, int actorId, DateTime now)
        {
            var changedIds = new List<int>();
            if (chairId != meeting.ChairId)
            {
                changedIds.Add(chairId);
            }
            if (secretaryId != null && secretaryId != meeting.SecretaryId)
            {
                changedIds.Add(secretaryId.Value);
            }

            if (changedIds.Count > 0)
            {
                var users = (await _meetingRepository.GetUsersByIdsAsync(changedIds)).ToDictionary(u => u.Id);
                if (changedIds.Any(userId => !users.ContainsKey(userId)))
                {
                    throw new AppException(ErrorCodes.ValidationError, "Người dùng không tồn tại");
                }
                var inactiveIds = users.Values.Where(u => !u.IsActive).Select(u => u.Id).OrderBy(userId => userId).ToArray();
                if (inactiveIds.Length > 0)
                {
                    throw new AppException(ErrorCodes.UserInactive, extensions: new Dictionary<string, object?> { ["userIds"] = inactiveIds });
                }
            }

            foreach (var userId in changedIds)
            {
                var existing = meeting.Participants.FirstOrDefault(p => p.UserId == userId);
                if (existing != null)
                {
                    existing.IsRequired = true;
                }
                else
                {
                    meeting.Participants.Add(new MeetingParticipant
                    {
                        MeetingId = meeting.Id,
                        UserId = userId,
                        IsRequired = true,
                        InvitedBy = actorId,
                        InvitedAt = now
                    });
                }
            }

            meeting.ChairId = chairId;
            meeting.SecretaryId = secretaryId;
        }

        // FR-MTG-10. Phạm vi "all" chỉ Admin (403); các phạm vi khác tính theo người đang đăng nhập, kể cả Admin
        public async Task<PagedResultDTO<MeetingListItemDTO>> GetListAsync(int userId, bool isAdmin, MeetingQueryDTO query)
        {
            if (query.Scope == MeetingListScope.All && !isAdmin)
            {
                throw new AppException(ErrorCodes.Forbidden);
            }

            var page = query.Page < 1 ? 1 : query.Page;
            var pageSize = query.PageSize < 1 ? MeetingQueryDTO.DefaultPageSize : Math.Min(query.PageSize, MeetingQueryDTO.MaxPageSize);
            var sortByTitle = string.Equals(query.SortBy, "title", StringComparison.OrdinalIgnoreCase);

            // Lời mời và cuộc họp tham gia xếp gần nhất trước; lịch sử xếp mới nhất trước.
            var descending = !sortByTitle && query.Scope is not (MeetingListScope.Upcoming or MeetingListScope.Accepted or MeetingListScope.Invited);

            var criteria = new MeetingSearchCriteria(
                userId,
                query.Scope,
                // Ngày lọc là ngày UTC, "đến ngày" gồm cả ngày đó
                query.From == null ? null : DateTime.SpecifyKind(query.From.Value.Date, DateTimeKind.Utc),
                query.To == null ? null : DateTime.SpecifyKind(query.To.Value.Date.AddDays(1), DateTimeKind.Utc),
                query.Status,
                query.Keyword,
                sortByTitle ? MeetingSortField.Title : MeetingSortField.StartTime,
                descending,
                page,
                pageSize,
                query.ProjectId, query.IsRoomBooking);

            var (rows, totalItems) = await _meetingRepository.SearchAsync(criteria);
            var conflictingIds = new HashSet<int>();
            foreach (var row in rows.Where(row => row.MyResponse != null && row.MyResponse != ParticipantResponse.Declined
                && row.Status is MeetingStatus.Scheduled or MeetingStatus.InProgress))
            {
                var conflicts = await _meetingRepository.FindBusyParticipantsAsync(new[] { userId }, row.StartTime, row.EndTime, row.Id, includePending: true);
                if (conflicts.Count > 0) conflictingIds.Add(row.Id);
            }
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            return new PagedResultDTO<MeetingListItemDTO>
            {
                Items = rows.Select(row => new MeetingListItemDTO
                {
                    Id = row.Id,
                    IsRoomBooking = row.IsRoomBooking,
                    ExpectedAttendees = row.ExpectedAttendees,
                    Title = row.Title,
                    StartTime = row.StartTime,
                    EndTime = row.EndTime,
                    Type = row.Type,
                    RoomId = row.RoomId,
                    RoomName = row.RoomName,
                    Status = row.Status,
                    DisplayLabel = row.IsRoomBooking ? BookingDisplayLabel(row.Status, row.StartTime, row.EndTime, now)
                        : GetDisplayLabel(row.Status, row.StartTime, row.EndTime, now),
                    IsPrivate = row.IsPrivate,
                    Organizer = ToUserDTO(row.Organizer),
                    SeriesId = row.SeriesId,
                    ParticipantCount = row.ParticipantCount,
                    HasTimeConflict = conflictingIds.Contains(row.Id),
                    // Chỉ hỏi nhanh khi chưa trả lời (đã trả lời thì đổi ở trang chi tiết); qua giờ kết thúc thì không còn nhận phản hồi
                    CanRespond = row.MyResponse == ParticipantResponse.Pending && row.Organizer.Id != userId && row.EndTime > now
                        && row.Status is MeetingStatus.Scheduled or MeetingStatus.InProgress,
                    MyResponse = row.MyResponse
                }).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                TotalPages = (int)Math.Ceiling(totalItems / (double)pageSize)
            };
        }

        // FR-MTG-11, 3B.1: người không xem được thì 404. Người tham dự khác không thấy Nháp
        public async Task<MeetingGetResult> GetAsync(int id, int userId, bool isAdmin)
        {
            var meeting = await _meetingRepository.GetByIdAsync(id);
            if (meeting == null || !await CanViewAsync(_meetingRepository, meeting, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.NotFound);
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var dto = ToDTO(meeting, meeting.IsRoomBooking
                ? BookingDisplayLabel(meeting.Status, meeting.StartTime, meeting.EndTime, now)
                : GetDisplayLabel(meeting.Status, meeting.StartTime, meeting.EndTime, now));
            dto.AllowedActions = ComputeAllowedActions(meeting, userId, isAdmin, now);
            return new MeetingGetResult(dto, ToETag(meeting.RowVersion));
        }

        // SRS 3B.1: các thao tác người đang xem được làm với cuộc họp, để giao diện ẩn / hiện nút (SRS 9.1). Phản ánh đúng điều kiện của từng thao tác ở các hàm bên dưới
        internal static List<string> ComputeAllowedActions(Meeting meeting, int userId, bool isAdmin, DateTime now)
        {
            var status = meeting.Status;
            var isOrganizer = meeting.OrganizerId == userId;
            var isChair = meeting.ChairId == userId;
            var isSecretary = meeting.SecretaryId == userId;
            var isHost = isAdmin || isOrganizer || isChair;
            var self = meeting.Participants.FirstOrDefault(p => p.UserId == userId);
            var isDraftOrScheduled = status is MeetingStatus.Draft or MeetingStatus.Scheduled;
            var isOpen = status is MeetingStatus.Draft or MeetingStatus.Scheduled or MeetingStatus.InProgress;

            var actions = new List<string>();
            if (meeting.IsRoomBooking)
            {
                if ((isAdmin || isOrganizer) && status == MeetingStatus.Scheduled && now < meeting.StartTime)
                {
                    actions.Add(MeetingActions.Edit);
                    actions.Add(MeetingActions.Cancel);
                }
                if (self != null && !isOrganizer && status == MeetingStatus.Scheduled && now < meeting.EndTime)
                {
                    actions.Add(MeetingActions.Respond);
                }
                return actions;
            }
            void Allow(bool condition, string action)
            {
                if (condition)
                {
                    actions.Add(action);
                }
            }

            Allow(isHost && isDraftOrScheduled, MeetingActions.Edit);
            Allow(isHost && status == MeetingStatus.Draft, MeetingActions.Publish);
            Allow((isHost || isSecretary) && status == MeetingStatus.Scheduled && ToVietnamDate(now) >= ToVietnamDate(meeting.StartTime), MeetingActions.Start);
            Allow(isHost && status == MeetingStatus.InProgress, MeetingActions.Close);
            Allow(isHost && status == MeetingStatus.Closed, MeetingActions.Reopen);
            Allow(isHost && status == MeetingStatus.Scheduled, MeetingActions.Cancel);
            Allow((isAdmin || isOrganizer) && status == MeetingStatus.Draft, MeetingActions.Delete);
            Allow(isOpen && (isHost || (self != null && meeting.GuestsCanInviteOthers && self.Response != ParticipantResponse.Declined)), MeetingActions.AddParticipants);
            Allow(isHost && isDraftOrScheduled, MeetingActions.RemoveParticipants);
            Allow(self != null && !isOrganizer && now < meeting.EndTime && (status is MeetingStatus.Scheduled or MeetingStatus.InProgress), MeetingActions.Respond);
            Allow((isChair || isSecretary) && status == MeetingStatus.InProgress, MeetingActions.TakeAttendance);
            Allow(isOpen && (isAdmin || isOrganizer || isChair || isSecretary), MeetingActions.ManageAgenda);
            Allow((isChair || isSecretary) && status == MeetingStatus.InProgress, MeetingActions.MarkAgendaDiscussed);
            // BR-MIN-01, BR-MIN-05, BR-MIN-06: biên bản và việc cần làm sau họp do chủ trì hoặc thư ký, khi Đang họp
            Allow((isChair || isSecretary) && status == MeetingStatus.InProgress, MeetingActions.EditMinutes);
            Allow((isChair || isSecretary) && status == MeetingStatus.InProgress, MeetingActions.ManageTasks);
            return actions;
        }

        // FR-MTG-12, BR-MTG-10: chỉ để hiển thị, không đổi trạng thái
        internal static string BookingDisplayLabel(MeetingStatus status, DateTime start, DateTime end, DateTime now) =>
            status == MeetingStatus.Cancelled ? "Đã hủy" : now >= end ? "Đã qua" : now >= start ? "Đang trong giờ đặt" : "Sắp tới";

        private static void ValidateBookingOptions(MeetingType type, bool draft, bool recurrence, bool otherChair,
            int? secretary, int? project, int agendaCount)
        {
            if (type != MeetingType.Offline || draft || recurrence || otherChair || secretary != null || project != null || agendaCount > 0)
            {
                throw new AppException(ErrorCodes.ValidationError, "Đặt phòng nhanh không có nháp, lặp lại hoặc thông tin điều hành cuộc họp");
            }
        }

        private async Task ValidateBookingCapacityAsync(int? roomId, int? expected)
        {
            if (expected is < 1 or > 500)
            {
                throw new AppException(ErrorCodes.ValidationError, "Số người dự kiến từ 1 đến 500");
            }
            if (roomId is int id && expected is int count)
            {
                var room = await _meetingRepository.GetRoomAsync(id);
                if (room != null && room.Capacity < count)
                {
                    throw new AppException(ErrorCodes.ValidationError, $"Tổng số người ({count}), gồm người đặt và người tham gia, vượt sức chứa phòng ({room.Capacity} chỗ). Hãy giảm số người hoặc đổi phòng.");
                }
            }
        }

        private static string? GetDisplayLabel(MeetingStatus status, DateTime start, DateTime end, DateTime now)
        {
            return status switch
            {
                MeetingStatus.Scheduled when now >= start => "Quá giờ – chưa bắt đầu",
                MeetingStatus.InProgress when now >= end => "Đang họp – quá giờ",
                _ => null
            };
        }

        // Thành viên dự án xem được cuộc họp của dự án, trừ Nháp và Riêng tư (BR-MTG-19, SRS 3B.1)
        internal static async Task<bool> CanViewAsync(IMeetingRepository meetingRepository, Meeting meeting, int userId, bool isAdmin)
        {
            if (CanView(meeting, userId, isAdmin))
            {
                return true;
            }

            return meeting.ProjectId is int projectId
                && meeting.Status != MeetingStatus.Draft
                && !meeting.IsPrivate
                && await meetingRepository.IsProjectMemberAsync(projectId, userId);
        }

        // BR-MTG-19, FR-MTG-23: người gắn dự án phải là thành viên (trừ Admin) → 403; dự án đã lưu trữ → 409
        private async Task ValidateProjectAsync(int? projectId, int userId, bool isAdmin)
        {
            if (projectId == null)
            {
                return;
            }

            var project = await _meetingRepository.GetProjectAsync(projectId.Value)
                ?? throw new AppException(ErrorCodes.ValidationError, "Dự án không tồn tại");
            if (!isAdmin && !await _meetingRepository.IsProjectMemberAsync(project.Id, userId))
            {
                throw new AppException(ErrorCodes.Forbidden);
            }
            if (project.IsArchived)
            {
                throw new AppException(ErrorCodes.ProjectArchived);
            }
        }

        internal static bool CanView(Meeting meeting, int userId, bool isAdmin)
        {
            if (isAdmin || meeting.OrganizerId == userId || meeting.ChairId == userId || meeting.SecretaryId == userId)
            {
                return true;
            }

            return meeting.Status != MeetingStatus.Draft && meeting.Participants.Any(p => p.UserId == userId);
        }

        // BR-MTG-01. Định dạng và thứ tự luôn kiểm tra; giới hạn "từ bây giờ" và 180 ngày (checkWindow) chỉ áp dụng khi lên lịch hoặc đổi thời gian
        private static void ValidateTime(DateTime start, DateTime end, DateTime now, bool checkWindow)
        {
            if (start.Ticks % TimeSpan.TicksPerMinute != 0 || end.Ticks % TimeSpan.TicksPerMinute != 0)
            {
                throw new AppException(ErrorCodes.ValidationError, "Thời gian phải tròn phút (giây bằng 0)");
            }
            if (end <= start)
            {
                throw new AppException(ErrorCodes.ValidationError, "Thời gian kết thúc phải sau thời gian bắt đầu");
            }
            if (end - start > MaxDuration)
            {
                throw new AppException(ErrorCodes.ValidationError, "Cuộc họp dài tối đa 24 giờ");
            }

            if (checkWindow)
            {
                if (start < now)
                {
                    throw new AppException(ErrorCodes.ValidationError, "Thời gian bắt đầu phải từ bây giờ trở đi");
                }
                if (start.Date > now.Date.AddDays(BookingWindowDays))
                {
                    throw new AppException(ErrorCodes.ValidationError, $"Chỉ đặt lịch trong vòng {BookingWindowDays} ngày tới");
                }
            }
        }

        // BR-MTG-03
        private static void ValidateTypeAndLink(MeetingType type, int? roomId, string? onlineLink)
        {
            var needsRoom = type is MeetingType.Offline or MeetingType.Hybrid;
            var needsLink = type is MeetingType.Online or MeetingType.Hybrid;

            if (needsRoom && roomId == null)
            {
                throw new AppException(ErrorCodes.ValidationError, "Cuộc họp trực tiếp hoặc kết hợp phải chọn phòng họp");
            }
            if (!needsRoom && roomId != null)
            {
                throw new AppException(ErrorCodes.ValidationError, "Cuộc họp trực tuyến không chọn phòng họp");
            }
            if (needsLink && onlineLink == null)
            {
                throw new AppException(ErrorCodes.ValidationError, "Cuộc họp trực tuyến hoặc kết hợp phải có link họp");
            }
            if (!needsLink && onlineLink != null)
            {
                throw new AppException(ErrorCodes.ValidationError, "Cuộc họp trực tiếp không có link họp");
            }
            if (onlineLink != null
                && !(Uri.TryCreate(onlineLink, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)))
            {
                throw new AppException(ErrorCodes.ValidationError, "Link họp phải là địa chỉ http hoặc https đầy đủ");
            }
        }

        // BR-MTG-02, BR-ROOM-02: phòng phải tồn tại và đang hoạt động
        private async Task ValidateRoomAsync(int? roomId)
        {
            if (roomId is not int id)
            {
                return;
            }

            var room = await _meetingRepository.GetRoomAsync(id)
                ?? throw new AppException(ErrorCodes.ValidationError, "Phòng họp không tồn tại");
            if (!room.IsActive)
            {
                throw new AppException(ErrorCodes.RoomInactive);
            }
        }

        // BR-MTG-07, BR-MTG-08, BR-MTG-15, BR-GEN-03
        private async Task<Dictionary<int, MeetingParticipant>> BuildParticipantsAsync(
            int organizerId, int chairId, CreateMeetingRequestDTO request, DateTime now)
        {
            var requestedUserIds = new HashSet<int>(request.Participants.Select(p => p.UserId)) { chairId };
            if (request.SecretaryId is int secretaryId)
            {
                requestedUserIds.Add(secretaryId);
            }

            var users = (await _meetingRepository.GetUsersByIdsAsync(requestedUserIds)).ToDictionary(u => u.Id);
            if (requestedUserIds.Any(id => !users.ContainsKey(id)))
            {
                throw new AppException(ErrorCodes.ValidationError, "Người dùng không tồn tại");
            }
            var inactiveIds = users.Values.Where(u => !u.IsActive).Select(u => u.Id).OrderBy(id => id).ToArray();
            if (inactiveIds.Length > 0)
            {
                throw new AppException(ErrorCodes.UserInactive, extensions: new Dictionary<string, object?> { ["userIds"] = inactiveIds });
            }

            var participants = new Dictionary<int, MeetingParticipant>();

            void Add(int userId, bool isRequired, ParticipantResponse response = ParticipantResponse.Pending)
            {
                if (participants.TryGetValue(userId, out var existing))
                {
                    existing.IsRequired |= isRequired;
                    return;
                }

                participants[userId] = new MeetingParticipant
                {
                    UserId = userId,
                    IsRequired = isRequired,
                    Response = response,
                    RespondedAt = response == ParticipantResponse.Pending ? null : now,
                    InvitedBy = organizerId,
                    InvitedAt = now
                };
            }

            // Người tổ chức luôn Accepted (BR-MTG-07)
            Add(organizerId, true, ParticipantResponse.Accepted);
            Add(chairId, true);
            if (request.SecretaryId is int secretary)
            {
                Add(secretary, true);
            }
            foreach (var participant in request.Participants)
            {
                Add(participant.UserId, participant.IsRequired);
            }

            if (request.DepartmentIds.Count > 0)
            {
                var departmentIds = request.DepartmentIds.Distinct().ToList();
                var existingDepartmentIds = await _meetingRepository.GetExistingDepartmentIdsAsync(departmentIds);
                if (existingDepartmentIds.Count != departmentIds.Count)
                {
                    throw new AppException(ErrorCodes.ValidationError, "Phòng ban không tồn tại");
                }

                // Phán đoán: SRS không nói cờ bắt buộc khi mời cả phòng ban, đặt là không bắt buộc
                foreach (var memberId in await _meetingRepository.GetActiveDepartmentMemberIdsAsync(departmentIds))
                {
                    Add(memberId, false);
                }
            }

            if (participants.Count > MaxParticipants)
            {
                throw new AppException(ErrorCodes.TooManyParticipants);
            }

            return participants;
        }

        // BR-MTG-20: người trình bày phải là người tham dự
        private static void ValidateAgenda(List<MeetingAgendaItemInputDTO> items, Dictionary<int, MeetingParticipant> participants)
        {
            if (items.Any(item => item.PresenterId is int presenterId && !participants.ContainsKey(presenterId)))
            {
                throw new AppException(ErrorCodes.ValidationError, "Người trình bày phải là người tham dự cuộc họp");
            }
        }

        // FR-MTG-03: kèm danh sách phòng trống thay thế (FR-ROOM-04)
        private async Task<AppException> BuildRoomConflictAsync(DateTime start, DateTime end, int participantCount)
        {
            return new AppException(ErrorCodes.RoomConflict, extensions: new Dictionary<string, object?>
            {
                ["suggestedRooms"] = await FindSuggestedRoomsAsync(start, end, participantCount)
            });
        }

        private async Task<List<SuggestedRoomDTO>> FindSuggestedRoomsAsync(DateTime start, DateTime end, int participantCount)
        {
            var rooms = await _meetingRepository.FindAvailableRoomsAsync(start, end, participantCount, MaxSuggestedRooms);
            return rooms.Select(r => new SuggestedRoomDTO { Id = r.Id, Name = r.Name, Capacity = r.Capacity }).ToList();
        }

        private static string ToETag(byte[] rowVersion)
        {
            return $"\"{Convert.ToBase64String(rowVersion)}\"";
        }

        private static string MeetingLink(int meetingId) => $"/Meetings/Details/{meetingId}";

        // BR-GEN-01: giờ hiển thị theo giờ Việt Nam (UTC+7)
        private static string FormatTime(DateTime utc) => utc.AddHours(7).ToString("dd/MM/yyyy HH:mm");

        private async Task NotifyAsync(string type, IEnumerable<int> recipientIds, int actorId, Meeting meeting, string title, string message)
        {
            var ids = recipientIds.Where(id => !meeting.IsRoomBooking || id != meeting.OrganizerId).ToList();
            if (ids.Count == 0)
            {
                return;
            }

            if (meeting.IsRoomBooking)
            {
                title = title.Replace("Cuộc họp", "Lượt đặt phòng").Replace("Lời mời họp", "Lời mời sử dụng phòng");
                message = message.Replace("Cuộc họp", "Lượt đặt phòng").Replace("cuộc họp", "lượt sử dụng phòng");
            }
            await _notificationService.NotifyAsync(type, ids, actorId, title, message, "Meeting", meeting.Id,
                meeting.IsRoomBooking ? $"/Rooms/Booking/{meeting.Id}" : MeetingLink(meeting.Id));
        }

        private Task NotifyInvitedAsync(Meeting meeting, IEnumerable<int> recipientIds, int actorId, int occurrenceCount = 1)
        {
            if (occurrenceCount > 1)
            {
                // Một thông báo cho cả chuỗi, trỏ tới buổi đầu tiên, thay vì một thông báo cho từng buổi
                return NotifyAsync(NotificationTypes.MeetingInvited, recipientIds, actorId, meeting,
                    $"Lời mời họp định kỳ: {meeting.Title}",
                    $"Bạn được mời tham dự chuỗi {occurrenceCount} cuộc họp \"{meeting.Title}\", buổi đầu lúc {FormatTime(meeting.StartTime)}.");
            }

            return NotifyAsync(NotificationTypes.MeetingInvited, recipientIds, actorId, meeting,
                $"Lời mời họp: {meeting.Title}",
                $"Bạn được mời tham dự cuộc họp \"{meeting.Title}\" lúc {FormatTime(meeting.StartTime)}.");
        }

        // BR-GEN-03
        private static string DisplayName(AppUser user)
        {
            if (user.IsAnonymized)
            {
                return "Người dùng đã xóa";
            }
            return user.IsActive ? user.FullName : $"{user.FullName} (đã vô hiệu)";
        }

        private static MeetingUserDTO ToUserDTO(AppUser user)
        {
            return new MeetingUserDTO { Id = user.Id, FullName = DisplayName(user) };
        }

        private static MeetingDTO ToDTO(Meeting meeting, string? displayLabel)
        {
            return new MeetingDTO
            {
                Id = meeting.Id,
                IsRoomBooking = meeting.IsRoomBooking,
                ExpectedAttendees = meeting.ExpectedAttendees,
                HoldExpiresAt = meeting.HoldExpiresAt,
                Title = meeting.Title,
                Description = meeting.Description,
                StartTime = meeting.StartTime,
                EndTime = meeting.EndTime,
                Type = meeting.Type,
                RoomId = meeting.RoomId,
                RoomName = meeting.Room?.Name,
                OnlineLink = meeting.OnlineLink,
                Organizer = ToUserDTO(meeting.Organizer),
                Chair = ToUserDTO(meeting.Chair),
                Secretary = meeting.Secretary == null ? null : ToUserDTO(meeting.Secretary),
                ProjectId = meeting.ProjectId,
                ProjectName = meeting.Project?.Name,
                IsPrivate = meeting.IsPrivate,
                GuestsCanInviteOthers = meeting.GuestsCanInviteOthers,
                Status = meeting.Status,
                DisplayLabel = displayLabel,
                StartedAt = meeting.StartedAt,
                ClosedAt = meeting.ClosedAt,
                CancelReason = meeting.CancelReason,
                CancelledAt = meeting.CancelledAt,
                SeriesId = meeting.SeriesId,
                OriginalStartTime = meeting.OriginalStartTime,
                Participants = meeting.Participants
                    .OrderByDescending(p => p.UserId == meeting.OrganizerId)
                    .ThenByDescending(p => p.IsRequired)
                    .ThenBy(p => DisplayName(p.User), StringComparer.CurrentCultureIgnoreCase)
                    .Select(p => new MeetingParticipantDTO
                    {
                        UserId = p.UserId,
                        FullName = DisplayName(p.User),
                        IsRequired = p.IsRequired,
                        Response = p.Response,
                        ResponseComment = p.ResponseComment,
                        Attendance = p.Attendance
                    })
                    .ToList(),
                AgendaItems = meeting.AgendaItems
                    .OrderBy(a => a.SortOrder)
                    .Select(a => new MeetingAgendaItemDTO
                    {
                        Id = a.Id,
                        SortOrder = a.SortOrder,
                        Title = a.Title,
                        PresenterId = a.PresenterId,
                        PresenterName = a.Presenter == null ? null : DisplayName(a.Presenter),
                        IsDiscussed = a.IsDiscussed
                    })
                    .ToList()
            };
        }
    }
}
