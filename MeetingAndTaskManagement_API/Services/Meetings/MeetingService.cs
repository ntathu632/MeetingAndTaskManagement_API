using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Meetings;
using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Meetings;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Meetings
{
    public class MeetingService : IMeetingService
    {
        // BR-MTG-01
        private static readonly TimeSpan MaxDuration = TimeSpan.FromHours(24);
        private const int BookingWindowDays = 180;
        // BR-MTG-15
        private const int MaxParticipants = 500;
        // FR-MTG-03: số phòng trống gợi ý kèm lỗi trùng phòng
        private const int MaxSuggestedRooms = 5;

        private readonly IMeetingRepository _meetingRepository;
        private readonly TimeProvider _timeProvider;

        public MeetingService(IMeetingRepository meetingRepository, TimeProvider timeProvider)
        {
            _meetingRepository = meetingRepository;
            _timeProvider = timeProvider;
        }

        // FR-MTG-01, 02, 03, 18, 20, 21. Chưa làm: lặp lại, cảnh báo mềm (BR-MTG-04), gắn dự án, thông báo
        public async Task<MeetingCreateResult> CreateAsync(int organizerId, CreateMeetingRequestDTO request)
        {
            if (request.Recurrence != null)
            {
                throw new AppException(ErrorCodes.ValidationError, "Tạo cuộc họp lặp lại chưa được hỗ trợ");
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var start = request.StartTime!.Value.UtcDateTime;
            var end = request.EndTime!.Value.UtcDateTime;
            var type = request.Type!.Value;
            var status = request.SaveAsDraft ? MeetingStatus.Draft : MeetingStatus.Scheduled;

            ValidateTime(start, end, now, checkWindow: status == MeetingStatus.Scheduled);
            ValidateTypeAndLink(type, request.RoomId, request.OnlineLink);

            var chairId = request.ChairId ?? organizerId;
            var participants = await BuildParticipantsAsync(organizerId, chairId, request, now);
            ValidateAgenda(request.AgendaItems, participants);
            await ValidateRoomAsync(request.RoomId);

            var meeting = new Meeting
            {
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

            // BR-MTG-02: Nháp không giữ phòng nên không kiểm tra và không khóa
            var roomToLock = status == MeetingStatus.Scheduled ? request.RoomId : null;
            await _meetingRepository.RunWithRoomLockAsync(roomToLock, async () =>
            {
                if (roomToLock is int roomId && await _meetingRepository.HasRoomConflictAsync(roomId, start, end))
                {
                    throw await BuildRoomConflictAsync(start, end, participants.Count);
                }

                _meetingRepository.Add(meeting);
                await _meetingRepository.SaveChangesAsync();
                return meeting.Id;
            });

            return new MeetingCreateResult(
                new MeetingCreatedDTO { Id = meeting.Id, OccurrenceCount = 1, Status = meeting.Status },
                ToETag(meeting.RowVersion));
        }

        // FR-MTG-07, 21. Chỉ phạm vi "buổi này" (chưa có chuỗi lặp). Chưa làm: cảnh báo mềm, thông báo, gắn dự án
        public async Task<MeetingGetResult> UpdateAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, UpdateMeetingRequestDTO request)
        {
            var meeting = await LoadForManageAsync(id, userId, isAdmin, organizerOnly: false);
            // BR-MTG-05
            if (meeting.Status is not (MeetingStatus.Draft or MeetingStatus.Scheduled))
            {
                throw new AppException(ErrorCodes.MeetingNotEditable);
            }
            EnsureRowVersion(meeting, expectedRowVersion);

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var start = request.StartTime!.Value.UtcDateTime;
            var end = request.EndTime!.Value.UtcDateTime;
            var type = request.Type!.Value;
            var chairId = request.ChairId!.Value;
            var timeChanged = start != meeting.StartTime || end != meeting.EndTime;
            var roomChanged = request.RoomId != meeting.RoomId;

            // BR-MTG-01: giới hạn "từ bây giờ" chỉ áp dụng khi đổi thời gian, để sửa tiêu đề của cuộc họp đã quá giờ vẫn được
            ValidateTime(start, end, now, checkWindow: meeting.Status == MeetingStatus.Scheduled && timeChanged);
            ValidateTypeAndLink(type, request.RoomId, request.OnlineLink);
            // BR-ROOM-02: phòng ngừng hoạt động không được chọn khi đổi phòng hoặc dời lịch
            if (roomChanged || timeChanged)
            {
                await ValidateRoomAsync(request.RoomId);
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
            meeting.IsPrivate = request.IsPrivate;
            meeting.GuestsCanInviteOthers = request.GuestsCanInviteOthers;

            // BR-MTG-02: Nháp không giữ phòng; chỉ cần kiểm tra và khóa khi cuộc họp đã lên lịch và phòng hoặc giờ đổi
            var roomToLock = meeting.Status == MeetingStatus.Scheduled && (roomChanged || timeChanged) ? request.RoomId : null;
            try
            {
                await _meetingRepository.RunWithRoomLockAsync(roomToLock, async () =>
                {
                    if (roomToLock is int roomId && await _meetingRepository.HasRoomConflictAsync(roomId, start, end, meeting.Id))
                    {
                        throw await BuildRoomConflictAsync(start, end, meeting.Participants.Count);
                    }

                    await _meetingRepository.SaveChangesAsync();
                    return meeting.Id;
                });
            }
            catch (ConcurrencyConflictException)
            {
                throw new AppException(ErrorCodes.ConcurrencyConflict);
            }

            return await GetAsync(id, userId, isAdmin);
        }

        // FR-MTG-19, BR-MTG-21: Scheduled → InProgress khi hôm nay (giờ Việt Nam) ≥ ngày bắt đầu
        public Task<MeetingGetResult> StartAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion)
        {
            return TransitionAsync(id, userId, isAdmin, expectedRowVersion, MeetingStatus.Scheduled, MeetingStatus.InProgress,
                (meeting, now) =>
                {
                    if (ToVietnamDate(now) < ToVietnamDate(meeting.StartTime))
                    {
                        throw InvalidTransition(meeting.Status, MeetingStatus.InProgress);
                    }

                    meeting.StartedAt = now;
                });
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
            return TransitionAsync(id, userId, isAdmin, expectedRowVersion, MeetingStatus.Scheduled, MeetingStatus.Cancelled,
                (meeting, now) =>
                {
                    meeting.CancelReason = request.Reason;
                    meeting.CancelledAt = now;
                    meeting.CancelledBy = userId;
                });
        }

        // Khung chung cho các chuyển trạng thái ở bảng 6.12 (người tổ chức, chủ trì, Admin): 404 → 403 → 409 trạng thái → 412 phiên bản.
        // Chưa làm: thông báo MEETING_CLOSED / MEETING_CANCELLED và nhật ký
        private async Task<MeetingGetResult> TransitionAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion,
            MeetingStatus from, MeetingStatus to, Action<Meeting, DateTime>? apply)
        {
            var meeting = await LoadForManageAsync(id, userId, isAdmin, organizerOnly: false);
            if (meeting.Status != from)
            {
                throw InvalidTransition(meeting.Status, to);
            }
            EnsureRowVersion(meeting, expectedRowVersion);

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
        // Chưa làm: cảnh báo mềm (BR-MTG-04) và thông báo MEETING_INVITED
        public async Task<MeetingGetResult> PublishAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion)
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

                    meeting.Status = MeetingStatus.Scheduled;
                    await _meetingRepository.SaveChangesAsync();
                    return meeting.Id;
                });
            }
            catch (ConcurrencyConflictException)
            {
                throw new AppException(ErrorCodes.ConcurrencyConflict);
            }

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
        }

        // Người không xem được thì 404; xem được nhưng không có quyền thao tác thì 403 (3B.1).
        // organizerOnly: chỉ người tổ chức và Admin (xóa Nháp); ngược lại thêm chủ trì (sửa, gửi lời mời, bắt đầu, kết thúc, hủy...)
        private async Task<Meeting> LoadForManageAsync(int id, int userId, bool isAdmin, bool organizerOnly)
        {
            var meeting = await _meetingRepository.GetTrackedByIdAsync(id);
            if (meeting == null || !CanView(meeting, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.NotFound);
            }

            var allowed = isAdmin || meeting.OrganizerId == userId || (!organizerOnly && meeting.ChairId == userId);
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

            // Phán đoán: Sắp tới xếp tăng dần theo giờ bắt đầu, các phạm vi còn lại xếp mới nhất trước; theo tiêu đề thì A-Z
            var descending = !sortByTitle && query.Scope != MeetingListScope.Upcoming;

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
                pageSize);

            var (rows, totalItems) = await _meetingRepository.SearchAsync(criteria);
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            return new PagedResultDTO<MeetingListItemDTO>
            {
                Items = rows.Select(row => new MeetingListItemDTO
                {
                    Id = row.Id,
                    Title = row.Title,
                    StartTime = row.StartTime,
                    EndTime = row.EndTime,
                    Type = row.Type,
                    RoomId = row.RoomId,
                    RoomName = row.RoomName,
                    Status = row.Status,
                    DisplayLabel = GetDisplayLabel(row.Status, row.StartTime, row.EndTime, now),
                    IsPrivate = row.IsPrivate,
                    Organizer = ToUserDTO(row.Organizer),
                    SeriesId = row.SeriesId,
                    ParticipantCount = row.ParticipantCount,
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
            if (meeting == null || !CanView(meeting, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.NotFound);
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            return new MeetingGetResult(ToDTO(meeting, GetDisplayLabel(meeting.Status, meeting.StartTime, meeting.EndTime, now)), ToETag(meeting.RowVersion));
        }

        // FR-MTG-12, BR-MTG-10: chỉ để hiển thị, không đổi trạng thái
        private static string? GetDisplayLabel(MeetingStatus status, DateTime start, DateTime end, DateTime now)
        {
            return status switch
            {
                MeetingStatus.Scheduled when now >= start => "Quá giờ – chưa bắt đầu",
                MeetingStatus.InProgress when now >= end => "Đang họp – quá giờ",
                _ => null
            };
        }

        private static bool CanView(Meeting meeting, int userId, bool isAdmin)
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
            var rooms = await _meetingRepository.FindAvailableRoomsAsync(start, end, participantCount, MaxSuggestedRooms);
            return new AppException(ErrorCodes.RoomConflict, extensions: new Dictionary<string, object?>
            {
                ["suggestedRooms"] = rooms.Select(r => new SuggestedRoomDTO { Id = r.Id, Name = r.Name, Capacity = r.Capacity }).ToList()
            });
        }

        private static string ToETag(byte[] rowVersion)
        {
            return $"\"{Convert.ToBase64String(rowVersion)}\"";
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
