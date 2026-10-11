using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Meetings;
using MeetingAndTaskManagement_API.Services.Meetings;
using MeetingAndTaskManagement_API.Services.Notifications;
using MeetingAndTaskManagement_API.Tests.Services.Notifications;
using MeetingAndTaskManagement_Contracts.DTO.Meetings;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using MeetingAttendance = MeetingAndTaskManagement_Contracts.Enums.Attendance;

namespace MeetingAndTaskManagement_API.Tests.Services
{
    public class MeetingServiceCreateTests
    {
        // Thứ Hai 2026-10-12 08:00 UTC
        private static readonly DateTimeOffset Now = new(2026, 10, 12, 8, 0, 0, TimeSpan.Zero);
        private static readonly DateTimeOffset Start = Now.AddDays(1).AddHours(2);

        private const int OrganizerId = 1;

        private static FakeMeetingRepository NewRepository()
        {
            var users = new List<AppUser>
            {
                new() { Id = 1, FullName = "Tổ chức", IsActive = true, DepartmentId = 10 },
                new() { Id = 2, FullName = "Chủ trì", IsActive = true, DepartmentId = 10 },
                new() { Id = 3, FullName = "Thư ký", IsActive = true },
                new() { Id = 4, FullName = "Người dự", IsActive = true, DepartmentId = 10 },
                new() { Id = 5, FullName = "Đã nghỉ", IsActive = false },
                new() { Id = 6, FullName = "Thành viên PB khác", IsActive = true, DepartmentId = 11 },
                new() { Id = 7, FullName = "Đã nghỉ cùng PB", IsActive = false, DepartmentId = 10 }
            };
            var rooms = new List<Room>
            {
                new() { Id = 1, Name = "Phòng S1", Capacity = 6, IsActive = true },
                new() { Id = 2, Name = "Phòng M1", Capacity = 15, IsActive = true },
                new() { Id = 3, Name = "Phòng đóng", Capacity = 10, IsActive = false }
            };
            return new FakeMeetingRepository(users, rooms);
        }

        private static MeetingService NewService(FakeMeetingRepository repository, INotificationService? notifications = null) =>
            new(repository, new FixedTimeProvider(Now), notifications ?? new RecordingNotificationService());

        private static CreateMeetingRequestDTO Request(Action<CreateMeetingRequestDTO>? change = null)
        {
            var request = new CreateMeetingRequestDTO
            {
                Title = "Họp giao ban",
                StartTime = Start,
                EndTime = Start.AddHours(1),
                Type = MeetingType.Offline,
                RoomId = 1
            };
            change?.Invoke(request);
            return request;
        }

        private static async Task<AppException> Fail(MeetingService service, CreateMeetingRequestDTO request) =>
            await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(OrganizerId, request));

        [Fact]
        public async Task Create_Scheduled_SavesMeetingAndReturnsStatusAndETag()
        {
            var repository = NewRepository();
            var service = NewService(repository);

            var result = await service.CreateAsync(OrganizerId, Request());

            Assert.Equal(MeetingStatus.Scheduled, result.Meeting.Status);
            Assert.Equal(1, result.Meeting.OccurrenceCount);
            Assert.Null(result.Meeting.SeriesId);
            Assert.StartsWith("\"", result.ETag);
            var saved = Assert.Single(repository.Meetings);
            Assert.Equal(OrganizerId, saved.OrganizerId);
            Assert.Equal(OrganizerId, saved.CreatedBy);
            Assert.Equal(Start.UtcDateTime, saved.StartTime);
        }

        [Fact]
        public async Task Create_ChairDefaultsToOrganizer_AndKeyPeopleAreRequiredParticipants()
        {
            var repository = NewRepository();
            var service = NewService(repository);

            await service.CreateAsync(OrganizerId, Request(r => { r.ChairId = 2; r.SecretaryId = 3; }));

            var saved = repository.Meetings.Single();
            Assert.Equal(2, saved.ChairId);
            Assert.Equal(3, saved.SecretaryId);
            var byUser = saved.Participants.ToDictionary(p => p.UserId);
            Assert.Equal(new[] { 1, 2, 3 }, byUser.Keys.OrderBy(id => id));
            Assert.All(byUser.Values, p => Assert.True(p.IsRequired));
            Assert.Equal(ParticipantResponse.Accepted, byUser[1].Response);
            Assert.Equal(ParticipantResponse.Pending, byUser[2].Response);
            Assert.Equal(ParticipantResponse.Pending, byUser[3].Response);

            await service.CreateAsync(OrganizerId, Request(r => { r.StartTime = Start.AddDays(1); r.EndTime = Start.AddDays(1).AddHours(1); }));
            Assert.Equal(OrganizerId, repository.Meetings.Last().ChairId);
        }

        [Fact]
        public async Task Create_MergesParticipantsAndDepartmentMembers_WithoutDuplicatesOrInactiveMembers()
        {
            var repository = NewRepository();
            var service = NewService(repository);

            await service.CreateAsync(OrganizerId, Request(r =>
            {
                r.Participants = new() { new() { UserId = 4, IsRequired = true }, new() { UserId = 4, IsRequired = false } };
                r.DepartmentIds = new() { 10 };
            }));

            var participants = repository.Meetings.Single().Participants.ToDictionary(p => p.UserId);
            // Phòng ban 10: người 1, 2, 4 đang hoạt động; người 7 đã vô hiệu bị bỏ qua
            Assert.Equal(new[] { 1, 2, 4 }, participants.Keys.OrderBy(id => id));
            Assert.True(participants[4].IsRequired);
            Assert.False(participants.ContainsKey(7));
        }

        [Fact]
        public async Task Create_DepartmentMembersAreOptional()
        {
            var repository = NewRepository();
            var service = NewService(repository);

            await service.CreateAsync(OrganizerId, Request(r => r.DepartmentIds = new() { 10 }));

            var participants = repository.Meetings.Single().Participants.ToDictionary(p => p.UserId);
            Assert.True(participants[1].IsRequired);
            Assert.False(participants[4].IsRequired);
            Assert.False(participants[2].IsRequired);
        }

        [Fact]
        public async Task Create_RejectsUnknownDepartment()
        {
            var service = NewService(NewRepository());

            var exception = await Fail(service, Request(r => r.DepartmentIds = new() { 99 }));

            Assert.Equal(ErrorCodes.ValidationError, exception.Code);
        }

        [Fact]
        public async Task Create_RejectsInactiveChairSecretaryOrParticipant_ListingTheirIds()
        {
            var service = NewService(NewRepository());

            var chair = await Fail(service, Request(r => r.ChairId = 5));
            var participant = await Fail(service, Request(r => r.Participants = new() { new() { UserId = 5 } }));
            var unknown = await Fail(service, Request(r => r.SecretaryId = 99));

            Assert.Equal(ErrorCodes.UserInactive, chair.Code);
            Assert.Equal(new[] { 5 }, Assert.IsType<int[]>(chair.Extensions["userIds"]));
            Assert.Equal(ErrorCodes.UserInactive, participant.Code);
            Assert.Equal(ErrorCodes.ValidationError, unknown.Code);
        }

        [Fact]
        public async Task Create_RejectsMoreThan500Participants()
        {
            var repository = NewRepository();
            for (var id = 100; id < 100 + 500; id++)
            {
                repository.Users.Add(new AppUser { Id = id, FullName = $"U{id}", IsActive = true });
            }
            var service = NewService(repository);

            var exception = await Fail(service, Request(r =>
                r.Participants = Enumerable.Range(100, 500).Select(id => new MeetingParticipantInputDTO { UserId = id }).ToList()));

            Assert.Equal(ErrorCodes.TooManyParticipants, exception.Code);
        }

        [Theory]
        [InlineData(0, 0, "end-before")]
        [InlineData(-1, 0, "end-before")]
        [InlineData(0, 25, "too-long")]
        public async Task Create_RejectsInvalidTimeOrder_AndDurationOver24Hours(int endOffsetMinutes, int hours, string _)
        {
            var service = NewService(NewRepository());

            var exception = await Fail(service, Request(r =>
                r.EndTime = hours > 0 ? Start.AddHours(hours) : Start.AddMinutes(endOffsetMinutes)));

            Assert.Equal(ErrorCodes.ValidationError, exception.Code);
        }

        [Fact]
        public async Task Create_RejectsSecondsInTime()
        {
            var service = NewService(NewRepository());

            var exception = await Fail(service, Request(r => r.StartTime = Start.AddSeconds(30)));

            Assert.Equal(ErrorCodes.ValidationError, exception.Code);
        }

        [Fact]
        public async Task Create_Scheduled_RejectsStartInThePastOrBeyond180Days()
        {
            var service = NewService(NewRepository());

            var past = await Fail(service, Request(r => { r.StartTime = Now.AddHours(-1); r.EndTime = Now; }));
            var far = await Fail(service, Request(r => { r.StartTime = Now.AddDays(181); r.EndTime = Now.AddDays(181).AddHours(1); }));
            var edge = await service.CreateAsync(OrganizerId, Request(r => { r.StartTime = Now.AddDays(180); r.EndTime = Now.AddDays(180).AddHours(1); }));

            Assert.Equal(ErrorCodes.ValidationError, past.Code);
            Assert.Equal(ErrorCodes.ValidationError, far.Code);
            Assert.Equal(MeetingStatus.Scheduled, edge.Meeting.Status);
        }

        [Fact]
        public async Task Create_Draft_OnlyChecksFormatAndOrder_SoPastStartIsAllowed()
        {
            var repository = NewRepository();
            var service = NewService(repository);

            var result = await service.CreateAsync(OrganizerId, Request(r =>
            {
                r.SaveAsDraft = true;
                r.StartTime = Now.AddDays(-3);
                r.EndTime = Now.AddDays(-3).AddHours(1);
            }));

            Assert.Equal(MeetingStatus.Draft, result.Meeting.Status);
        }

        [Fact]
        public async Task Create_Draft_DoesNotHoldRoom_SoNoConflictCheckOrLock()
        {
            var repository = NewRepository();
            repository.ConflictingRoomIds.Add(1);
            var service = NewService(repository);

            var result = await service.CreateAsync(OrganizerId, Request(r => r.SaveAsDraft = true));

            Assert.Equal(MeetingStatus.Draft, result.Meeting.Status);
            Assert.Null(repository.LockedRoomId);
            Assert.Equal(0, repository.ConflictChecks);
        }

        [Fact]
        public async Task Create_RoomConflict_ThrowsWithSuggestedRoomsAndSavesNothing()
        {
            var repository = NewRepository();
            repository.ConflictingRoomIds.Add(1);
            var service = NewService(repository);

            var exception = await Fail(service, Request(r => r.Participants = new() { new() { UserId = 4 } }));

            Assert.Equal(ErrorCodes.RoomConflict, exception.Code);
            Assert.Equal(1, repository.LockedRoomId);
            var suggestions = Assert.IsType<List<SuggestedRoomDTO>>(exception.Extensions["suggestedRooms"]);
            Assert.Equal("Phòng M1", Assert.Single(suggestions).Name);
            Assert.Empty(repository.Meetings);
            Assert.Equal(2, repository.LastSuggestionMinCapacity);
        }

        [Fact]
        public async Task Create_Scheduled_LocksTheRoomWhileCheckingAndSaving()
        {
            var repository = NewRepository();
            var service = NewService(repository);

            await service.CreateAsync(OrganizerId, Request());

            Assert.Equal(1, repository.LockedRoomId);
            Assert.Equal(1, repository.ConflictChecks);
        }

        [Fact]
        public async Task Create_RejectsInactiveOrUnknownRoom()
        {
            var service = NewService(NewRepository());

            var inactive = await Fail(service, Request(r => r.RoomId = 3));
            var unknown = await Fail(service, Request(r => r.RoomId = 99));

            Assert.Equal(ErrorCodes.RoomInactive, inactive.Code);
            Assert.Equal(ErrorCodes.ValidationError, unknown.Code);
        }

        [Fact]
        public async Task Create_EnforcesRoomAndLinkRulesPerMeetingType()
        {
            var service = NewService(NewRepository());
            const string link = "https://meet.example.com/abc";

            var offlineNoRoom = await Fail(service, Request(r => r.RoomId = null));
            var offlineWithLink = await Fail(service, Request(r => r.OnlineLink = link));
            var onlineWithRoom = await Fail(service, Request(r => { r.Type = MeetingType.Online; r.OnlineLink = link; }));
            var onlineNoLink = await Fail(service, Request(r => { r.Type = MeetingType.Online; r.RoomId = null; }));
            var hybridNoLink = await Fail(service, Request(r => r.Type = MeetingType.Hybrid));
            var badLink = await Fail(service, Request(r => { r.Type = MeetingType.Online; r.RoomId = null; r.OnlineLink = "ftp://x.com/a"; }));
            var relativeLink = await Fail(service, Request(r => { r.Type = MeetingType.Online; r.RoomId = null; r.OnlineLink = "meet/abc"; }));

            Assert.All(new[] { offlineNoRoom, offlineWithLink, onlineWithRoom, onlineNoLink, hybridNoLink, badLink, relativeLink },
                e => Assert.Equal(ErrorCodes.ValidationError, e.Code));

            var online = await service.CreateAsync(OrganizerId, Request(r => { r.Type = MeetingType.Online; r.RoomId = null; r.OnlineLink = link; }));
            var hybrid = await service.CreateAsync(OrganizerId, Request(r => { r.Type = MeetingType.Hybrid; r.OnlineLink = link; r.StartTime = Start.AddDays(2); r.EndTime = Start.AddDays(2).AddHours(1); }));
            Assert.Equal(MeetingStatus.Scheduled, online.Meeting.Status);
            Assert.Equal(MeetingStatus.Scheduled, hybrid.Meeting.Status);
        }

        [Fact]
        public async Task Create_OnlineMeeting_DoesNotLockAnyRoom()
        {
            var repository = NewRepository();
            var service = NewService(repository);

            await service.CreateAsync(OrganizerId, Request(r => { r.Type = MeetingType.Online; r.RoomId = null; r.OnlineLink = "https://meet.example.com/x"; }));

            Assert.Null(repository.LockedRoomId);
        }

        [Fact]
        public async Task Create_SavesAgendaInOrder_AndPresenterMustBeAParticipant()
        {
            var repository = NewRepository();
            var service = NewService(repository);

            await service.CreateAsync(OrganizerId, Request(r =>
            {
                r.Participants = new() { new() { UserId = 4 } };
                r.AgendaItems = new() { new() { Title = "Báo cáo", PresenterId = 4 }, new() { Title = "Vướng mắc" } };
            }));
            var rejected = await Fail(service, Request(r => r.AgendaItems = new() { new() { Title = "Báo cáo", PresenterId = 6 } }));

            var items = repository.Meetings.Single().AgendaItems.OrderBy(a => a.SortOrder).ToList();
            Assert.Equal(new[] { "Báo cáo", "Vướng mắc" }, items.Select(a => a.Title));
            Assert.Equal(new double[] { 1, 2 }, items.Select(a => a.SortOrder));
            Assert.Equal(ErrorCodes.ValidationError, rejected.Code);
        }

        [Fact]
        public async Task Create_RejectsRecurrenceInsteadOfIgnoringIt()
        {
            var repository = NewRepository();
            var service = NewService(repository);

            var exception = await Fail(service, Request(r => r.Recurrence = new() { Rule = "FREQ=WEEKLY;COUNT=3" }));

            Assert.Equal(ErrorCodes.ValidationError, exception.Code);
            Assert.Empty(repository.Meetings);
        }

        [Fact]
        public async Task Get_AdminAndKeyPeopleSeeDraft_ButParticipantsAndStrangersDoNot()
        {
            var repository = NewRepository();
            var service = NewService(repository);
            var created = await service.CreateAsync(OrganizerId, Request(r =>
            {
                r.SaveAsDraft = true;
                r.ChairId = 2;
                r.SecretaryId = 3;
                r.Participants = new() { new() { UserId = 4 } };
            }));
            var id = created.Meeting.Id;

            Assert.Equal("Họp giao ban", (await service.GetAsync(id, 1, isAdmin: false)).Meeting.Title);
            Assert.Equal("Họp giao ban", (await service.GetAsync(id, 2, isAdmin: false)).Meeting.Title);
            Assert.Equal("Họp giao ban", (await service.GetAsync(id, 3, isAdmin: false)).Meeting.Title);
            Assert.Equal("Họp giao ban", (await service.GetAsync(id, 99, isAdmin: true)).Meeting.Title);
            var participant = await Assert.ThrowsAsync<AppException>(() => service.GetAsync(id, 4, isAdmin: false));
            var stranger = await Assert.ThrowsAsync<AppException>(() => service.GetAsync(id, 6, isAdmin: false));
            Assert.Equal(ErrorCodes.NotFound, participant.Code);
            Assert.Equal(ErrorCodes.NotFound, stranger.Code);
        }

        [Fact]
        public async Task Get_ScheduledMeeting_VisibleToParticipantsOnly_AndReturnsDetails()
        {
            var repository = NewRepository();
            var service = NewService(repository);
            var created = await service.CreateAsync(OrganizerId, Request(r =>
            {
                r.Participants = new() { new() { UserId = 4 } };
                r.AgendaItems = new() { new() { Title = "Báo cáo", PresenterId = 4 } };
            }));
            var id = created.Meeting.Id;

            var asParticipant = await service.GetAsync(id, 4, isAdmin: false);
            var stranger = await Assert.ThrowsAsync<AppException>(() => service.GetAsync(id, 6, isAdmin: false));
            var missing = await Assert.ThrowsAsync<AppException>(() => service.GetAsync(999, 1, isAdmin: true));

            Assert.Equal("Phòng S1", asParticipant.Meeting.RoomName);
            Assert.Equal("Tổ chức", asParticipant.Meeting.Organizer.FullName);
            Assert.Equal(2, asParticipant.Meeting.Participants.Count);
            Assert.Equal("Tổ chức", asParticipant.Meeting.Participants[0].FullName);
            Assert.Equal("Người dự", Assert.Single(asParticipant.Meeting.AgendaItems).PresenterName);
            Assert.Equal(ErrorCodes.NotFound, stranger.Code);
            Assert.Equal(ErrorCodes.NotFound, missing.Code);
        }

        [Fact]
        public async Task Get_ShowsAnonymizedAndInactiveUsersPerGen03()
        {
            var repository = NewRepository();
            var service = NewService(repository);
            var created = await service.CreateAsync(OrganizerId, Request(r => r.Participants = new() { new() { UserId = 4 } }));
            repository.Users.Single(u => u.Id == 4).IsActive = false;
            var anonymized = repository.Users.Single(u => u.Id == 1);
            anonymized.IsAnonymized = true;
            anonymized.IsActive = false;

            var detail = (await service.GetAsync(created.Meeting.Id, 99, isAdmin: true)).Meeting;

            Assert.Equal("Người dùng đã xóa", detail.Organizer.FullName);
            Assert.Contains(detail.Participants, p => p.FullName == "Người dự (đã vô hiệu)");
        }

        private static MeetingListRow Row(int id, MeetingStatus status, DateTimeOffset start, DateTimeOffset end, ParticipantResponse? mine = null) =>
            new(id, $"Họp {id}", start.UtcDateTime, end.UtcDateTime, MeetingType.Online, null, null, status, false, null,
                new AppUser { Id = 1, FullName = "Tổ chức", IsActive = true }, 3, mine);

        [Fact]
        public async Task GetList_DefaultsToUpcomingAscending_AndOtherScopesNewestFirst()
        {
            var repository = NewRepository();
            var service = NewService(repository);

            await service.GetListAsync(OrganizerId, isAdmin: false, new MeetingQueryDTO());
            var upcoming = repository.LastCriteria!;
            await service.GetListAsync(OrganizerId, isAdmin: false, new MeetingQueryDTO { Scope = MeetingListScope.Past });
            var past = repository.LastCriteria!;
            await service.GetListAsync(OrganizerId, isAdmin: false, new MeetingQueryDTO { Scope = MeetingListScope.Past, SortBy = "title" });
            var byTitle = repository.LastCriteria!;

            Assert.Equal(MeetingListScope.Upcoming, upcoming.Scope);
            Assert.False(upcoming.Descending);
            Assert.True(past.Descending);
            Assert.Equal(MeetingSortField.StartTime, past.SortBy);
            Assert.Equal(MeetingSortField.Title, byTitle.SortBy);
            Assert.False(byTitle.Descending);
            Assert.Equal(OrganizerId, upcoming.UserId);
        }

        [Fact]
        public async Task GetList_AllScopeIsForbiddenForNonAdmin_ButAllowedForAdmin()
        {
            var repository = NewRepository();
            var service = NewService(repository);

            var exception = await Assert.ThrowsAsync<AppException>(() =>
                service.GetListAsync(OrganizerId, isAdmin: false, new MeetingQueryDTO { Scope = MeetingListScope.All }));
            await service.GetListAsync(OrganizerId, isAdmin: true, new MeetingQueryDTO { Scope = MeetingListScope.All });

            Assert.Equal(ErrorCodes.Forbidden, exception.Code);
            Assert.Equal(MeetingListScope.All, repository.LastCriteria!.Scope);
        }

        [Fact]
        public async Task GetList_DateRangeIncludesTheWholeToDay_AsUtc()
        {
            var repository = NewRepository();
            var service = NewService(repository);

            await service.GetListAsync(OrganizerId, isAdmin: false, new MeetingQueryDTO
            {
                From = new DateTime(2026, 10, 15, 13, 30, 0),
                To = new DateTime(2026, 10, 20)
            });

            var criteria = repository.LastCriteria!;
            Assert.Equal(new DateTime(2026, 10, 15, 0, 0, 0, DateTimeKind.Utc), criteria.From);
            Assert.Equal(new DateTime(2026, 10, 21, 0, 0, 0, DateTimeKind.Utc), criteria.To);
        }

        [Fact]
        public async Task GetList_ClampsPagingAndPassesFilters()
        {
            var repository = NewRepository();
            repository.Rows.Add(Row(1, MeetingStatus.Scheduled, Start, Start.AddHours(1)));
            var service = NewService(repository);

            var result = await service.GetListAsync(OrganizerId, isAdmin: false, new MeetingQueryDTO
            {
                Page = 0,
                PageSize = 500,
                Status = MeetingStatus.Scheduled,
                Keyword = "giao ban"
            });

            Assert.Equal(1, result.Page);
            Assert.Equal(MeetingQueryDTO.MaxPageSize, result.PageSize);
            Assert.Equal(1, result.TotalPages);
            Assert.Equal(MeetingStatus.Scheduled, repository.LastCriteria!.Status);
            Assert.Equal("giao ban", repository.LastCriteria.Keyword);
        }

        [Fact]
        public async Task GetList_MapsRowAndShowsOverdueLabelsPerBrMtg10()
        {
            var repository = NewRepository();
            // Bây giờ = Now. Đã lên lịch nhưng quá giờ bắt đầu; đang họp nhưng quá giờ kết thúc; đã lên lịch ở tương lai; đang họp chưa quá giờ
            repository.Rows.Add(Row(1, MeetingStatus.Scheduled, Now.AddHours(-2), Now.AddHours(-1), ParticipantResponse.Accepted));
            repository.Rows.Add(Row(2, MeetingStatus.InProgress, Now.AddHours(-3), Now.AddHours(-1)));
            repository.Rows.Add(Row(3, MeetingStatus.Scheduled, Now.AddHours(1), Now.AddHours(2)));
            repository.Rows.Add(Row(4, MeetingStatus.InProgress, Now.AddHours(-1), Now.AddHours(1)));
            var service = NewService(repository);

            var items = (await service.GetListAsync(OrganizerId, isAdmin: false, new MeetingQueryDTO())).Items;

            Assert.Equal("Quá giờ – chưa bắt đầu", items[0].DisplayLabel);
            Assert.Equal("Đang họp – quá giờ", items[1].DisplayLabel);
            Assert.Null(items[2].DisplayLabel);
            Assert.Null(items[3].DisplayLabel);
            Assert.Equal(ParticipantResponse.Accepted, items[0].MyResponse);
            Assert.Null(items[1].MyResponse);
            Assert.Equal(3, items[0].ParticipantCount);
            Assert.Equal("Tổ chức", items[0].Organizer.FullName);
        }

        [Fact]
        public async Task Get_ShowsOverdueLabelInDetail()
        {
            var repository = NewRepository();
            var service = NewService(repository);
            var created = await service.CreateAsync(OrganizerId, Request());
            repository.Meetings.Single().StartTime = Now.AddMinutes(-5).UtcDateTime;

            var detail = (await service.GetAsync(created.Meeting.Id, OrganizerId, isAdmin: false)).Meeting;

            Assert.Equal("Quá giờ – chưa bắt đầu", detail.DisplayLabel);
        }

        private static UpdateMeetingRequestDTO UpdateRequest(Action<UpdateMeetingRequestDTO>? change = null)
        {
            var request = new UpdateMeetingRequestDTO
            {
                Title = "Họp giao ban (đã sửa)",
                StartTime = Start,
                EndTime = Start.AddHours(1),
                Type = MeetingType.Offline,
                RoomId = 1,
                ChairId = OrganizerId,
                GuestsCanInviteOthers = true
            };
            change?.Invoke(request);
            return request;
        }

        private static async Task<(FakeMeetingRepository Repository, MeetingService Service, Meeting Meeting)> CreateMeetingAsync(
            Action<CreateMeetingRequestDTO>? change = null)
        {
            var repository = NewRepository();
            var service = NewService(repository);
            await service.CreateAsync(OrganizerId, Request(change));
            return (repository, service, repository.Meetings.Single());
        }

        private static Task<MeetingGetResult> Update(MeetingService service, Meeting meeting, UpdateMeetingRequestDTO request,
            int userId = OrganizerId, bool isAdmin = false, byte[]? rowVersion = null) =>
            service.UpdateAsync(meeting.Id, userId, isAdmin, rowVersion ?? meeting.RowVersion, request);

        private static async Task<AppException> FailUpdate(MeetingService service, Meeting meeting, UpdateMeetingRequestDTO request,
            int userId = OrganizerId, bool isAdmin = false, byte[]? rowVersion = null) =>
            await Assert.ThrowsAsync<AppException>(() => Update(service, meeting, request, userId, isAdmin, rowVersion));

        [Fact]
        public async Task Update_ChangesFieldsAndReturnsDetail()
        {
            var (_, service, meeting) = await CreateMeetingAsync();

            var result = await Update(service, meeting, UpdateRequest(r =>
            {
                r.Description = "Mô tả mới";
                r.IsPrivate = true;
                r.GuestsCanInviteOthers = false;
            }));

            Assert.Equal("Họp giao ban (đã sửa)", result.Meeting.Title);
            Assert.Equal("Mô tả mới", result.Meeting.Description);
            Assert.True(result.Meeting.IsPrivate);
            Assert.False(result.Meeting.GuestsCanInviteOthers);
        }

        [Fact]
        public async Task Update_OnlyOrganizerChairAndAdminMayEdit()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r =>
            {
                r.ChairId = 2;
                r.SecretaryId = 3;
                r.Participants = new() { new() { UserId = 4 } };
            });
            var request = UpdateRequest(r => r.ChairId = 2);

            await Update(service, meeting, request, userId: 2);
            await Update(service, meeting, request, userId: 99, isAdmin: true);
            var secretary = await FailUpdate(service, meeting, request, userId: 3);
            var participant = await FailUpdate(service, meeting, request, userId: 4);
            var stranger = await FailUpdate(service, meeting, request, userId: 6);

            Assert.Equal(ErrorCodes.Forbidden, secretary.Code);
            Assert.Equal(ErrorCodes.Forbidden, participant.Code);
            Assert.Equal(ErrorCodes.NotFound, stranger.Code);
        }

        [Fact]
        public async Task Update_ThrowsNotFoundForUnknownMeeting()
        {
            var service = NewService(NewRepository());

            var exception = await Assert.ThrowsAsync<AppException>(() =>
                service.UpdateAsync(999, OrganizerId, false, new byte[8], UpdateRequest()));

            Assert.Equal(ErrorCodes.NotFound, exception.Code);
        }

        [Theory]
        [InlineData(MeetingStatus.InProgress)]
        [InlineData(MeetingStatus.Closed)]
        [InlineData(MeetingStatus.Cancelled)]
        public async Task Update_RejectsStatusesOtherThanDraftOrScheduled(MeetingStatus status)
        {
            var (_, service, meeting) = await CreateMeetingAsync();
            meeting.Status = status;

            var exception = await FailUpdate(service, meeting, UpdateRequest());

            Assert.Equal(ErrorCodes.MeetingNotEditable, exception.Code);
        }

        [Fact]
        public async Task Update_RejectsStaleRowVersion_AndConcurrentSave()
        {
            var (repository, service, meeting) = await CreateMeetingAsync();

            var stale = await FailUpdate(service, meeting, UpdateRequest(), rowVersion: new byte[] { 9, 9, 9, 9, 9, 9, 9, 9 });
            repository.FailNextSaveWithConcurrency = true;
            var concurrent = await FailUpdate(service, meeting, UpdateRequest());

            Assert.Equal(ErrorCodes.ConcurrencyConflict, stale.Code);
            Assert.Equal(ErrorCodes.ConcurrencyConflict, concurrent.Code);
        }

        [Fact]
        public async Task Update_ChangingTime_ResetsEveryResponseExceptTheOrganizers()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });
            var guest = meeting.Participants.Single(p => p.UserId == 4);
            guest.Response = ParticipantResponse.Declined;
            guest.ResponseComment = "Bận";
            guest.RespondedAt = Now.UtcDateTime;

            await Update(service, meeting, UpdateRequest(r => { r.StartTime = Start.AddHours(1); r.EndTime = Start.AddHours(2); }));

            Assert.Equal(ParticipantResponse.Pending, guest.Response);
            Assert.Null(guest.ResponseComment);
            Assert.Null(guest.RespondedAt);
            Assert.Equal(ParticipantResponse.Accepted, meeting.Participants.Single(p => p.UserId == OrganizerId).Response);
        }

        [Fact]
        public async Task Update_NotChangingTime_KeepsResponses()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });
            var guest = meeting.Participants.Single(p => p.UserId == 4);
            guest.Response = ParticipantResponse.Accepted;
            guest.ResponseComment = "OK";

            await Update(service, meeting, UpdateRequest(r => r.Title = "Chỉ đổi tiêu đề"));

            Assert.Equal(ParticipantResponse.Accepted, guest.Response);
            Assert.Equal("OK", guest.ResponseComment);
        }

        [Fact]
        public async Task Update_ChangingTimeToThePast_IsRejected_ButEditingAnOverdueMeetingWithoutMovingItIsAllowed()
        {
            var (_, service, meeting) = await CreateMeetingAsync();

            var past = await FailUpdate(service, meeting, UpdateRequest(r => { r.StartTime = Now.AddHours(-2); r.EndTime = Now.AddHours(-1); }));
            // Cuộc họp đã quá giờ bắt đầu nhưng chưa bắt đầu: vẫn sửa tiêu đề được khi không đổi giờ
            meeting.StartTime = Now.AddHours(-2).UtcDateTime;
            meeting.EndTime = Now.AddHours(-1).UtcDateTime;
            var overdue = await Update(service, meeting, UpdateRequest(r =>
            {
                r.Title = "Sửa tiêu đề";
                r.StartTime = Now.AddHours(-2);
                r.EndTime = Now.AddHours(-1);
            }));

            Assert.Equal(ErrorCodes.ValidationError, past.Code);
            Assert.Equal("Sửa tiêu đề", overdue.Meeting.Title);
        }

        [Fact]
        public async Task Update_ValidatesFormatAndTypeRulesLikeCreate()
        {
            var (_, service, meeting) = await CreateMeetingAsync();

            var order = await FailUpdate(service, meeting, UpdateRequest(r => r.EndTime = Start));
            var seconds = await FailUpdate(service, meeting, UpdateRequest(r => r.StartTime = Start.AddSeconds(5)));
            var noLink = await FailUpdate(service, meeting, UpdateRequest(r => { r.Type = MeetingType.Online; }));

            Assert.All(new[] { order, seconds, noLink }, e => Assert.Equal(ErrorCodes.ValidationError, e.Code));

            var online = await Update(service, meeting, UpdateRequest(r =>
            {
                r.Type = MeetingType.Online;
                r.RoomId = null;
                r.OnlineLink = "https://meet.example.com/x";
            }));
            Assert.Null(online.Meeting.RoomId);
        }

        [Fact]
        public async Task Update_RoomConflict_ChecksOtherMeetingsOnly_AndLeavesTheRoomUnchanged()
        {
            var (repository, service, meeting) = await CreateMeetingAsync();
            repository.ConflictingRoomIds.Add(2);
            repository.LockedRoomId = null;

            var exception = await FailUpdate(service, meeting, UpdateRequest(r => r.RoomId = 2));

            Assert.Equal(ErrorCodes.RoomConflict, exception.Code);
            Assert.Equal(2, repository.LockedRoomId);
            Assert.Equal(meeting.Id, repository.LastConflictExcludeId);
        }

        [Fact]
        public async Task Update_SameRoomAndTime_SkipsConflictCheckAndLock()
        {
            var (repository, service, meeting) = await CreateMeetingAsync();
            repository.ConflictingRoomIds.Add(1);
            repository.LockedRoomId = null;
            var checksBefore = repository.ConflictChecks;

            await Update(service, meeting, UpdateRequest(r => r.Title = "Chỉ đổi tiêu đề"));

            Assert.Equal(checksBefore, repository.ConflictChecks);
            Assert.Null(repository.LockedRoomId);
        }

        [Fact]
        public async Task Update_Draft_DoesNotHoldRoom_AndAllowsPastTimes()
        {
            var (repository, service, meeting) = await CreateMeetingAsync(r => r.SaveAsDraft = true);
            repository.ConflictingRoomIds.Add(2);
            repository.LockedRoomId = null;
            var checksBefore = repository.ConflictChecks;

            var result = await Update(service, meeting, UpdateRequest(r =>
            {
                r.RoomId = 2;
                r.StartTime = Now.AddDays(-5);
                r.EndTime = Now.AddDays(-5).AddHours(1);
            }));

            Assert.Equal(MeetingStatus.Draft, result.Meeting.Status);
            Assert.Equal(checksBefore, repository.ConflictChecks);
            Assert.Null(repository.LockedRoomId);
        }

        [Fact]
        public async Task Update_InactiveRoom_RejectedWhenChosenOrWhenMovingTheMeeting_ButNotForOtherEdits()
        {
            var (repository, service, meeting) = await CreateMeetingAsync();

            var chosen = await FailUpdate(service, meeting, UpdateRequest(r => r.RoomId = 3));
            repository.Rooms.Single(room => room.Id == 1).IsActive = false;
            var moved = await FailUpdate(service, meeting, UpdateRequest(r => { r.StartTime = Start.AddHours(2); r.EndTime = Start.AddHours(3); }));
            var titleOnly = await Update(service, meeting, UpdateRequest(r => r.Title = "Chỉ đổi tiêu đề"));

            Assert.Equal(ErrorCodes.RoomInactive, chosen.Code);
            Assert.Equal(ErrorCodes.RoomInactive, moved.Code);
            Assert.Equal("Chỉ đổi tiêu đề", titleOnly.Meeting.Title);
        }

        [Fact]
        public async Task Update_NewChairAndSecretary_AreAddedAsRequiredPendingParticipants_OldOnesStay()
        {
            var (_, service, meeting) = await CreateMeetingAsync();

            await Update(service, meeting, UpdateRequest(r => { r.ChairId = 2; r.SecretaryId = 3; }));

            var byUser = meeting.Participants.ToDictionary(p => p.UserId);
            Assert.Equal(2, meeting.ChairId);
            Assert.Equal(3, meeting.SecretaryId);
            Assert.True(byUser[2].IsRequired);
            Assert.Equal(ParticipantResponse.Pending, byUser[2].Response);
            Assert.Equal(OrganizerId, byUser[2].InvitedBy);
            Assert.True(byUser[3].IsRequired);
            Assert.True(byUser.ContainsKey(OrganizerId));
        }

        [Fact]
        public async Task Update_ChairWhoIsAlreadyOptionalParticipant_BecomesRequiredKeepingResponse()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r => r.Participants = new() { new() { UserId = 4, IsRequired = false } });
            var guest = meeting.Participants.Single(p => p.UserId == 4);
            guest.Response = ParticipantResponse.Tentative;

            await Update(service, meeting, UpdateRequest(r => r.ChairId = 4));

            Assert.True(guest.IsRequired);
            Assert.Equal(ParticipantResponse.Tentative, guest.Response);
        }

        [Fact]
        public async Task Update_RemovingSecretary_KeepsThemAsParticipant()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r => r.SecretaryId = 3);

            await Update(service, meeting, UpdateRequest(r => r.SecretaryId = null));

            Assert.Null(meeting.SecretaryId);
            Assert.Contains(meeting.Participants, p => p.UserId == 3);
        }

        [Fact]
        public async Task Update_RejectsInactiveOrUnknownNewChair_ButIgnoresAnUnchangedInactiveOne()
        {
            var (repository, service, meeting) = await CreateMeetingAsync(r => r.ChairId = 2);

            var inactive = await FailUpdate(service, meeting, UpdateRequest(r => r.ChairId = 5));
            var unknown = await FailUpdate(service, meeting, UpdateRequest(r => r.ChairId = 99));
            repository.Users.Single(u => u.Id == 2).IsActive = false;
            var unchanged = await Update(service, meeting, UpdateRequest(r => { r.ChairId = 2; r.Title = "Chủ trì cũ đã nghỉ"; }));

            Assert.Equal(ErrorCodes.UserInactive, inactive.Code);
            Assert.Equal(new[] { 5 }, Assert.IsType<int[]>(inactive.Extensions["userIds"]));
            Assert.Equal(ErrorCodes.ValidationError, unknown.Code);
            Assert.Equal("Chủ trì cũ đã nghỉ", unchanged.Meeting.Title);
        }

        private static Task<MeetingGetResult> Publish(MeetingService service, Meeting meeting,
            int userId = OrganizerId, bool isAdmin = false, byte[]? rowVersion = null) =>
            service.PublishAsync(meeting.Id, userId, isAdmin, rowVersion ?? meeting.RowVersion);

        private static async Task<AppException> FailPublish(MeetingService service, Meeting meeting,
            int userId = OrganizerId, bool isAdmin = false, byte[]? rowVersion = null) =>
            await Assert.ThrowsAsync<AppException>(() => Publish(service, meeting, userId, isAdmin, rowVersion));

        [Fact]
        public async Task Publish_MovesDraftToScheduled_ForOrganizerChairAndAdmin()
        {
            foreach (var (userId, isAdmin) in new[] { (OrganizerId, false), (2, false), (99, true) })
            {
                var (_, service, meeting) = await CreateMeetingAsync(r => { r.SaveAsDraft = true; r.ChairId = 2; });

                var result = await Publish(service, meeting, userId, isAdmin);

                Assert.Equal(MeetingStatus.Scheduled, result.Meeting.Status);
                Assert.Equal(MeetingStatus.Scheduled, meeting.Status);
            }
        }

        [Fact]
        public async Task Publish_LocksRoomAndChecksConflictExcludingTheMeetingItself()
        {
            var (repository, service, meeting) = await CreateMeetingAsync(r => r.SaveAsDraft = true);
            repository.LockedRoomId = null;

            await Publish(service, meeting);

            Assert.Equal(1, repository.LockedRoomId);
            Assert.Equal(meeting.Id, repository.LastConflictExcludeId);
        }

        [Fact]
        public async Task Publish_OnlineMeeting_NeedsNoRoomLock()
        {
            var (repository, service, meeting) = await CreateMeetingAsync(r =>
            {
                r.SaveAsDraft = true;
                r.Type = MeetingType.Online;
                r.RoomId = null;
                r.OnlineLink = "https://meet.example.com/x";
            });
            repository.LockedRoomId = null;

            var result = await Publish(service, meeting);

            Assert.Equal(MeetingStatus.Scheduled, result.Meeting.Status);
            Assert.Null(repository.LockedRoomId);
        }

        [Theory]
        [InlineData(MeetingStatus.Scheduled)]
        [InlineData(MeetingStatus.InProgress)]
        [InlineData(MeetingStatus.Closed)]
        [InlineData(MeetingStatus.Cancelled)]
        public async Task Publish_RejectsMeetingsThatAreNotDrafts(MeetingStatus status)
        {
            var (_, service, meeting) = await CreateMeetingAsync();
            meeting.Status = status;

            var exception = await FailPublish(service, meeting);

            Assert.Equal(ErrorCodes.InvalidStatusTransition, exception.Code);
            Assert.Equal(status.ToString(), exception.Extensions["from"]);
            Assert.Equal("Scheduled", exception.Extensions["to"]);
        }

        [Fact]
        public async Task Publish_Permissions_SecretaryGetsForbidden_ParticipantAndStrangerGetNotFound()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r =>
            {
                r.SaveAsDraft = true;
                r.SecretaryId = 3;
                r.Participants = new() { new() { UserId = 4 } };
            });

            var secretary = await FailPublish(service, meeting, userId: 3);
            var participant = await FailPublish(service, meeting, userId: 4);
            var stranger = await FailPublish(service, meeting, userId: 6);

            Assert.Equal(ErrorCodes.Forbidden, secretary.Code);
            Assert.Equal(ErrorCodes.NotFound, participant.Code);
            Assert.Equal(ErrorCodes.NotFound, stranger.Code);
            Assert.Equal(MeetingStatus.Draft, meeting.Status);
        }

        [Fact]
        public async Task Publish_RejectsStaleRowVersion_AndConcurrentSave()
        {
            var (repository, service, meeting) = await CreateMeetingAsync(r => r.SaveAsDraft = true);

            var stale = await FailPublish(service, meeting, rowVersion: new byte[] { 9, 9, 9, 9, 9, 9, 9, 9 });
            repository.FailNextSaveWithConcurrency = true;
            var concurrent = await FailPublish(service, meeting);

            Assert.Equal(ErrorCodes.ConcurrencyConflict, stale.Code);
            Assert.Equal(ErrorCodes.ConcurrencyConflict, concurrent.Code);
        }

        [Fact]
        public async Task Publish_RejectsDraftWhoseStartIsInThePastOrTooFar_AndStaysDraft()
        {
            var (_, service, past) = await CreateMeetingAsync(r =>
            {
                r.SaveAsDraft = true;
                r.StartTime = Now.AddDays(-1);
                r.EndTime = Now.AddDays(-1).AddHours(1);
            });
            var (_, serviceFar, far) = await CreateMeetingAsync(r =>
            {
                r.SaveAsDraft = true;
                r.StartTime = Now.AddDays(200);
                r.EndTime = Now.AddDays(200).AddHours(1);
            });

            var pastError = await FailPublish(service, past);
            var farError = await FailPublish(serviceFar, far);

            Assert.Equal(ErrorCodes.ValidationError, pastError.Code);
            Assert.Equal(ErrorCodes.ValidationError, farError.Code);
            Assert.Equal(MeetingStatus.Draft, past.Status);
            Assert.Equal(MeetingStatus.Draft, far.Status);
        }

        [Fact]
        public async Task Publish_RoomConflict_ThrowsWithSuggestionsAndKeepsDraft()
        {
            var (repository, service, meeting) = await CreateMeetingAsync(r => r.SaveAsDraft = true);
            repository.ConflictingRoomIds.Add(1);

            var exception = await FailPublish(service, meeting);

            Assert.Equal(ErrorCodes.RoomConflict, exception.Code);
            Assert.Equal("Phòng M1", Assert.Single(Assert.IsType<List<SuggestedRoomDTO>>(exception.Extensions["suggestedRooms"])).Name);
            Assert.Equal(MeetingStatus.Draft, meeting.Status);
        }

        [Fact]
        public async Task Publish_RejectsInactiveRoom_AndParticipantsDeactivatedSinceTheDraft()
        {
            var (repository, service, meeting) = await CreateMeetingAsync(r =>
            {
                r.SaveAsDraft = true;
                r.Participants = new() { new() { UserId = 4 } };
            });

            repository.Users.Single(u => u.Id == 4).IsActive = false;
            var inactiveUser = await FailPublish(service, meeting);
            repository.Users.Single(u => u.Id == 4).IsActive = true;
            repository.Rooms.Single(room => room.Id == 1).IsActive = false;
            var inactiveRoom = await FailPublish(service, meeting);

            Assert.Equal(ErrorCodes.UserInactive, inactiveUser.Code);
            Assert.Equal(new[] { 4 }, Assert.IsType<int[]>(inactiveUser.Extensions["userIds"]));
            Assert.Equal(ErrorCodes.RoomInactive, inactiveRoom.Code);
            Assert.Equal(MeetingStatus.Draft, meeting.Status);
        }

        [Fact]
        public async Task DeleteDraft_RemovesTheMeeting_ForOrganizerAndAdmin()
        {
            foreach (var (userId, isAdmin) in new[] { (OrganizerId, false), (99, true) })
            {
                var (repository, service, meeting) = await CreateMeetingAsync(r => r.SaveAsDraft = true);

                await service.DeleteDraftAsync(meeting.Id, userId, isAdmin, meeting.RowVersion);

                Assert.Empty(repository.Meetings);
            }
        }

        [Fact]
        public async Task DeleteDraft_ChairAndSecretaryAreForbidden_ParticipantAndStrangerGetNotFound()
        {
            var (repository, service, meeting) = await CreateMeetingAsync(r =>
            {
                r.SaveAsDraft = true;
                r.ChairId = 2;
                r.SecretaryId = 3;
                r.Participants = new() { new() { UserId = 4 } };
            });

            var chair = await Assert.ThrowsAsync<AppException>(() => service.DeleteDraftAsync(meeting.Id, 2, false, meeting.RowVersion));
            var secretary = await Assert.ThrowsAsync<AppException>(() => service.DeleteDraftAsync(meeting.Id, 3, false, meeting.RowVersion));
            var participant = await Assert.ThrowsAsync<AppException>(() => service.DeleteDraftAsync(meeting.Id, 4, false, meeting.RowVersion));
            var missing = await Assert.ThrowsAsync<AppException>(() => service.DeleteDraftAsync(999, OrganizerId, false, meeting.RowVersion));

            Assert.Equal(ErrorCodes.Forbidden, chair.Code);
            Assert.Equal(ErrorCodes.Forbidden, secretary.Code);
            Assert.Equal(ErrorCodes.NotFound, participant.Code);
            Assert.Equal(ErrorCodes.NotFound, missing.Code);
            Assert.Single(repository.Meetings);
        }

        [Theory]
        [InlineData(MeetingStatus.Scheduled)]
        [InlineData(MeetingStatus.InProgress)]
        [InlineData(MeetingStatus.Closed)]
        [InlineData(MeetingStatus.Cancelled)]
        public async Task DeleteDraft_RefusesAnythingThatIsNotADraft(MeetingStatus status)
        {
            var (repository, service, meeting) = await CreateMeetingAsync();
            meeting.Status = status;

            var exception = await Assert.ThrowsAsync<AppException>(() => service.DeleteDraftAsync(meeting.Id, OrganizerId, false, meeting.RowVersion));

            Assert.Equal(ErrorCodes.MeetingNotEditable, exception.Code);
            Assert.Single(repository.Meetings);
        }

        [Fact]
        public async Task DeleteDraft_RejectsStaleRowVersion_AndConcurrentSave()
        {
            var (repository, service, meeting) = await CreateMeetingAsync(r => r.SaveAsDraft = true);

            var stale = await Assert.ThrowsAsync<AppException>(() =>
                service.DeleteDraftAsync(meeting.Id, OrganizerId, false, new byte[] { 9, 9, 9, 9, 9, 9, 9, 9 }));
            repository.FailNextSaveWithConcurrency = true;
            var concurrent = await Assert.ThrowsAsync<AppException>(() =>
                service.DeleteDraftAsync(meeting.Id, OrganizerId, false, meeting.RowVersion));

            Assert.Equal(ErrorCodes.ConcurrencyConflict, stale.Code);
            Assert.Equal(ErrorCodes.ConcurrencyConflict, concurrent.Code);
        }

        private static async Task<AppException> FailTransition(Func<Task<MeetingGetResult>> action) =>
            await Assert.ThrowsAsync<AppException>(action);

        // Cuộc họp đã lên lịch và đã tới ngày bắt đầu (theo giờ Việt Nam)
        private static async Task<(FakeMeetingRepository Repository, MeetingService Service, Meeting Meeting)> CreateStartableMeetingAsync(
            Action<CreateMeetingRequestDTO>? change = null)
        {
            var created = await CreateMeetingAsync(change);
            created.Meeting.StartTime = Now.AddHours(1).UtcDateTime;
            created.Meeting.EndTime = Now.AddHours(2).UtcDateTime;
            return created;
        }

        [Fact]
        public async Task Start_MovesScheduledToInProgress_ForOrganizerChairAndAdmin()
        {
            foreach (var (userId, isAdmin) in new[] { (OrganizerId, false), (2, false), (99, true) })
            {
                var (_, service, meeting) = await CreateStartableMeetingAsync(r => r.ChairId = 2);

                var result = await service.StartAsync(meeting.Id, userId, isAdmin, meeting.RowVersion);

                Assert.Equal(MeetingStatus.InProgress, result.Meeting.Status);
                Assert.Equal(Now.UtcDateTime, meeting.StartedAt);
            }
        }

        [Fact]
        public async Task Start_RefusedBeforeTheStartDate_UsingVietnamTime()
        {
            var (repository, _, meeting) = await CreateMeetingAsync();
            // 17:30 UTC ngày 12/10 đã là 00:30 ngày 13/10 ở Việt Nam
            var lateEvening = new MeetingService(repository, new FixedTimeProvider(new DateTimeOffset(2026, 10, 12, 17, 30, 0, TimeSpan.Zero)), new RecordingNotificationService());

            // Cuộc họp bắt đầu 16:30 UTC ngày 13/10 = 23:30 ngày 13/10 ở Việt Nam: hôm nay (13/10) đã tới ngày bắt đầu
            meeting.StartTime = new DateTime(2026, 10, 13, 16, 30, 0, DateTimeKind.Utc);
            meeting.EndTime = meeting.StartTime.AddHours(1);
            var allowed = await lateEvening.StartAsync(meeting.Id, OrganizerId, false, meeting.RowVersion);

            meeting.Status = MeetingStatus.Scheduled;
            // Bắt đầu 17:30 UTC ngày 13/10 = 00:30 ngày 14/10 ở Việt Nam: chưa tới ngày
            meeting.StartTime = new DateTime(2026, 10, 13, 17, 30, 0, DateTimeKind.Utc);
            meeting.EndTime = meeting.StartTime.AddHours(1);
            var refused = await FailTransition(() => lateEvening.StartAsync(meeting.Id, OrganizerId, false, meeting.RowVersion));

            Assert.Equal(MeetingStatus.InProgress, allowed.Meeting.Status);
            Assert.Equal(ErrorCodes.InvalidStatusTransition, refused.Code);
            Assert.Equal(MeetingStatus.Scheduled, meeting.Status);
        }

        [Fact]
        public async Task Start_RefusedWhenTheMeetingStartsTomorrow_AndStaysScheduled()
        {
            var (_, service, meeting) = await CreateMeetingAsync();

            var exception = await FailTransition(() => service.StartAsync(meeting.Id, OrganizerId, false, meeting.RowVersion));

            Assert.Equal(ErrorCodes.InvalidStatusTransition, exception.Code);
            Assert.Equal("Scheduled", exception.Extensions["from"]);
            Assert.Equal("InProgress", exception.Extensions["to"]);
            Assert.Equal(MeetingStatus.Scheduled, meeting.Status);
            Assert.Null(meeting.StartedAt);
        }

        [Theory]
        [InlineData(MeetingStatus.Draft)]
        [InlineData(MeetingStatus.InProgress)]
        [InlineData(MeetingStatus.Closed)]
        [InlineData(MeetingStatus.Cancelled)]
        public async Task Start_OnlyFromScheduled(MeetingStatus status)
        {
            var (_, service, meeting) = await CreateStartableMeetingAsync();
            meeting.Status = status;

            var exception = await FailTransition(() => service.StartAsync(meeting.Id, OrganizerId, false, meeting.RowVersion));

            Assert.Equal(ErrorCodes.InvalidStatusTransition, exception.Code);
            Assert.Equal(status.ToString(), exception.Extensions["from"]);
        }

        [Fact]
        public async Task Transitions_Permissions_SecretaryAndParticipantForbidden_StrangerNotFound_UnknownNotFound()
        {
            var (_, service, meeting) = await CreateStartableMeetingAsync(r =>
            {
                r.SecretaryId = 3;
                r.Participants = new() { new() { UserId = 4 } };
            });

            var secretary = await FailTransition(() => service.StartAsync(meeting.Id, 3, false, meeting.RowVersion));
            var participant = await FailTransition(() => service.StartAsync(meeting.Id, 4, false, meeting.RowVersion));
            var stranger = await FailTransition(() => service.StartAsync(meeting.Id, 6, false, meeting.RowVersion));
            var unknown = await FailTransition(() => service.StartAsync(999, OrganizerId, false, meeting.RowVersion));
            var cancelForbidden = await FailTransition(() => service.CancelAsync(meeting.Id, 4, false, meeting.RowVersion, new CancelMeetingRequestDTO { Reason = "x" }));

            Assert.Equal(ErrorCodes.Forbidden, secretary.Code);
            Assert.Equal(ErrorCodes.Forbidden, participant.Code);
            Assert.Equal(ErrorCodes.NotFound, stranger.Code);
            Assert.Equal(ErrorCodes.NotFound, unknown.Code);
            Assert.Equal(ErrorCodes.Forbidden, cancelForbidden.Code);
            Assert.Equal(MeetingStatus.Scheduled, meeting.Status);
        }

        [Fact]
        public async Task Transitions_RejectStaleRowVersion_AndConcurrentSave()
        {
            var (repository, service, meeting) = await CreateStartableMeetingAsync();

            var stale = await FailTransition(() => service.StartAsync(meeting.Id, OrganizerId, false, new byte[] { 9, 9, 9, 9, 9, 9, 9, 9 }));
            repository.FailNextSaveWithConcurrency = true;
            var concurrent = await FailTransition(() => service.StartAsync(meeting.Id, OrganizerId, false, meeting.RowVersion));

            Assert.Equal(ErrorCodes.ConcurrencyConflict, stale.Code);
            Assert.Equal(ErrorCodes.ConcurrencyConflict, concurrent.Code);
        }

        [Fact]
        public async Task Close_MovesInProgressToClosed_AndRecordsTheTime()
        {
            var (_, service, meeting) = await CreateStartableMeetingAsync();
            await service.StartAsync(meeting.Id, OrganizerId, false, meeting.RowVersion);

            var result = await service.CloseAsync(meeting.Id, OrganizerId, false, meeting.RowVersion);

            Assert.Equal(MeetingStatus.Closed, result.Meeting.Status);
            Assert.Equal(Now.UtcDateTime, meeting.ClosedAt);
            Assert.Equal(Now.UtcDateTime, result.Meeting.ClosedAt);
        }

        [Theory]
        [InlineData(MeetingStatus.Draft)]
        [InlineData(MeetingStatus.Scheduled)]
        [InlineData(MeetingStatus.Closed)]
        [InlineData(MeetingStatus.Cancelled)]
        public async Task Close_OnlyFromInProgress(MeetingStatus status)
        {
            var (_, service, meeting) = await CreateStartableMeetingAsync();
            meeting.Status = status;

            var exception = await FailTransition(() => service.CloseAsync(meeting.Id, OrganizerId, false, meeting.RowVersion));

            Assert.Equal(ErrorCodes.InvalidStatusTransition, exception.Code);
            Assert.Equal("Closed", exception.Extensions["to"]);
        }

        [Fact]
        public async Task Reopen_MovesClosedBackToInProgress_AndAllowsClosingAgain()
        {
            var (_, service, meeting) = await CreateStartableMeetingAsync();
            await service.StartAsync(meeting.Id, OrganizerId, false, meeting.RowVersion);
            await service.CloseAsync(meeting.Id, OrganizerId, false, meeting.RowVersion);

            var reopened = await service.ReopenAsync(meeting.Id, 99, true, meeting.RowVersion);
            var closedAgain = await service.CloseAsync(meeting.Id, OrganizerId, false, meeting.RowVersion);

            Assert.Equal(MeetingStatus.InProgress, reopened.Meeting.Status);
            Assert.Equal(MeetingStatus.Closed, closedAgain.Meeting.Status);
        }

        [Theory]
        [InlineData(MeetingStatus.Draft)]
        [InlineData(MeetingStatus.Scheduled)]
        [InlineData(MeetingStatus.InProgress)]
        [InlineData(MeetingStatus.Cancelled)]
        public async Task Reopen_OnlyFromClosed(MeetingStatus status)
        {
            var (_, service, meeting) = await CreateStartableMeetingAsync();
            meeting.Status = status;

            var exception = await FailTransition(() => service.ReopenAsync(meeting.Id, OrganizerId, false, meeting.RowVersion));

            Assert.Equal(ErrorCodes.InvalidStatusTransition, exception.Code);
        }

        [Fact]
        public async Task Cancel_MovesScheduledToCancelled_RecordingReasonTimeAndPerson()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r => r.ChairId = 2);

            var result = await service.CancelAsync(meeting.Id, 2, false, meeting.RowVersion, new CancelMeetingRequestDTO { Reason = "Trùng lịch công tác" });

            Assert.Equal(MeetingStatus.Cancelled, result.Meeting.Status);
            Assert.Equal("Trùng lịch công tác", result.Meeting.CancelReason);
            Assert.Equal(Now.UtcDateTime, result.Meeting.CancelledAt);
            Assert.Equal(2, meeting.CancelledBy);
        }

        [Theory]
        [InlineData(MeetingStatus.Draft)]
        [InlineData(MeetingStatus.InProgress)]
        [InlineData(MeetingStatus.Closed)]
        [InlineData(MeetingStatus.Cancelled)]
        public async Task Cancel_OnlyFromScheduled_AndCancelledIsFinal(MeetingStatus status)
        {
            var (_, service, meeting) = await CreateMeetingAsync();
            meeting.Status = status;

            var exception = await FailTransition(() => service.CancelAsync(meeting.Id, OrganizerId, false, meeting.RowVersion, new CancelMeetingRequestDTO { Reason = "x" }));

            Assert.Equal(ErrorCodes.InvalidStatusTransition, exception.Code);
            Assert.Equal("Cancelled", exception.Extensions["to"]);
            Assert.Null(meeting.CancelReason);
            Assert.Equal(status, meeting.Status);
        }

        [Fact]
        public async Task Cancel_DoesNotTouchTheParticipants()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });
            meeting.Participants.Single(p => p.UserId == 4).Response = ParticipantResponse.Accepted;

            await service.CancelAsync(meeting.Id, OrganizerId, false, meeting.RowVersion, new CancelMeetingRequestDTO { Reason = "x" });

            Assert.Equal(ParticipantResponse.Accepted, meeting.Participants.Single(p => p.UserId == 4).Response);
        }

        private static RespondToMeetingRequestDTO Respond(ParticipantResponse response, string? comment = null) =>
            new() { Response = response, Comment = comment };

        [Theory]
        [InlineData(ParticipantResponse.Accepted)]
        [InlineData(ParticipantResponse.Declined)]
        [InlineData(ParticipantResponse.Tentative)]
        public async Task Respond_RecordsResponseCommentAndTime(ParticipantResponse response)
        {
            var (_, service, meeting) = await CreateMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });

            await service.RespondAsync(meeting.Id, 4, false, Respond(response, "  Trùng lịch công tác  "));

            var participant = meeting.Participants.Single(p => p.UserId == 4);
            Assert.Equal(response, participant.Response);
            Assert.Equal("Trùng lịch công tác", participant.ResponseComment);
            Assert.Equal(Now.UtcDateTime, participant.RespondedAt);
        }

        [Fact]
        public async Task Respond_CanBeChangedManyTimes_AndCommentIsClearedWhenLeftEmpty()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });
            var participant = meeting.Participants.Single(p => p.UserId == 4);

            await service.RespondAsync(meeting.Id, 4, false, Respond(ParticipantResponse.Declined, "Bận"));
            await service.RespondAsync(meeting.Id, 4, false, Respond(ParticipantResponse.Tentative, "   "));
            await service.RespondAsync(meeting.Id, 4, false, Respond(ParticipantResponse.Accepted));

            Assert.Equal(ParticipantResponse.Accepted, participant.Response);
            Assert.Null(participant.ResponseComment);
        }

        [Fact]
        public async Task Respond_OnlyChangesTheCallersOwnRow()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r => r.Participants = new() { new() { UserId = 4 }, new() { UserId = 6 } });

            await service.RespondAsync(meeting.Id, 4, false, Respond(ParticipantResponse.Declined));

            Assert.Equal(ParticipantResponse.Pending, meeting.Participants.Single(p => p.UserId == 6).Response);
            Assert.Equal(ParticipantResponse.Accepted, meeting.Participants.Single(p => p.UserId == OrganizerId).Response);
        }

        [Fact]
        public async Task Respond_RejectsPending_AsAValidationError()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });

            var exception = await Assert.ThrowsAsync<AppException>(() =>
                service.RespondAsync(meeting.Id, 4, false, Respond(ParticipantResponse.Pending)));

            Assert.Equal(ErrorCodes.ValidationError, exception.Code);
        }

        [Fact]
        public async Task Respond_ChairAndSecretaryMayRespond_OrganizerMayNot()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r => { r.ChairId = 2; r.SecretaryId = 3; });

            await service.RespondAsync(meeting.Id, 2, false, Respond(ParticipantResponse.Accepted));
            await service.RespondAsync(meeting.Id, 3, false, Respond(ParticipantResponse.Tentative));
            var organizer = await Assert.ThrowsAsync<AppException>(() =>
                service.RespondAsync(meeting.Id, OrganizerId, false, Respond(ParticipantResponse.Declined)));

            Assert.Equal(ParticipantResponse.Accepted, meeting.Participants.Single(p => p.UserId == 2).Response);
            Assert.Equal(ParticipantResponse.Tentative, meeting.Participants.Single(p => p.UserId == 3).Response);
            Assert.Equal(ErrorCodes.Forbidden, organizer.Code);
            Assert.Equal(ParticipantResponse.Accepted, meeting.Participants.Single(p => p.UserId == OrganizerId).Response);
        }

        [Fact]
        public async Task Respond_AdminOnlyWhenInvitedThemselves()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });

            var notInvited = await Assert.ThrowsAsync<AppException>(() =>
                service.RespondAsync(meeting.Id, 99, true, Respond(ParticipantResponse.Accepted)));
            meeting.Participants.Add(new MeetingParticipant { MeetingId = meeting.Id, UserId = 99, InvitedBy = OrganizerId });
            await service.RespondAsync(meeting.Id, 99, true, Respond(ParticipantResponse.Declined));

            Assert.Equal(ErrorCodes.Forbidden, notInvited.Code);
            Assert.Equal(ParticipantResponse.Declined, meeting.Participants.Single(p => p.UserId == 99).Response);
        }

        [Fact]
        public async Task Respond_StrangerAndUnknownMeetingAreNotFound_AndDraftIsHiddenFromParticipants()
        {
            var (_, service, scheduled) = await CreateMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });
            var (_, draftService, draft) = await CreateMeetingAsync(r =>
            {
                r.SaveAsDraft = true;
                r.Participants = new() { new() { UserId = 4 } };
            });

            var stranger = await Assert.ThrowsAsync<AppException>(() => service.RespondAsync(scheduled.Id, 6, false, Respond(ParticipantResponse.Accepted)));
            var unknown = await Assert.ThrowsAsync<AppException>(() => service.RespondAsync(999, 4, false, Respond(ParticipantResponse.Accepted)));
            var onDraft = await Assert.ThrowsAsync<AppException>(() => draftService.RespondAsync(draft.Id, 4, false, Respond(ParticipantResponse.Accepted)));

            Assert.Equal(ErrorCodes.NotFound, stranger.Code);
            Assert.Equal(ErrorCodes.NotFound, unknown.Code);
            Assert.Equal(ErrorCodes.NotFound, onDraft.Code);
        }

        [Theory]
        [InlineData(MeetingStatus.Draft)]
        [InlineData(MeetingStatus.Closed)]
        [InlineData(MeetingStatus.Cancelled)]
        public async Task Respond_ClosedToResponsesOutsideScheduledAndInProgress(MeetingStatus status)
        {
            var (_, service, meeting) = await CreateMeetingAsync(r => r.SecretaryId = 3);
            meeting.Status = status;

            var exception = await Assert.ThrowsAsync<AppException>(() => service.RespondAsync(meeting.Id, 3, false, Respond(ParticipantResponse.Accepted)));

            Assert.Equal(ErrorCodes.MeetingClosed, exception.Code);
            Assert.Equal(ParticipantResponse.Pending, meeting.Participants.Single(p => p.UserId == 3).Response);
        }

        [Fact]
        public async Task Respond_StillAllowedWhileTheMeetingIsInProgress()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });
            meeting.Status = MeetingStatus.InProgress;

            await service.RespondAsync(meeting.Id, 4, false, Respond(ParticipantResponse.Declined, "Có việc đột xuất"));

            Assert.Equal(ParticipantResponse.Declined, meeting.Participants.Single(p => p.UserId == 4).Response);
        }

        private static AddMeetingParticipantsRequestDTO AddRequest(bool isRequired = false, int[]? users = null, int[]? departments = null) => new()
        {
            IsRequired = isRequired,
            UserIds = (users ?? Array.Empty<int>()).ToList(),
            DepartmentIds = (departments ?? Array.Empty<int>()).ToList()
        };

        [Fact]
        public async Task AddParticipants_OrganizerInvitesUsersAndDepartments_AsPendingWithTheChosenFlag()
        {
            var (_, service, meeting) = await CreateMeetingAsync();

            var list = await service.AddParticipantsAsync(meeting.Id, OrganizerId, false, AddRequest(isRequired: true, users: new[] { 3 }, departments: new[] { 11 }));

            var byUser = meeting.Participants.ToDictionary(p => p.UserId);
            // Phòng ban 11 chỉ có người 6
            Assert.Equal(new[] { 1, 3, 6 }, byUser.Keys.OrderBy(id => id));
            Assert.True(byUser[3].IsRequired);
            Assert.True(byUser[6].IsRequired);
            Assert.Equal(ParticipantResponse.Pending, byUser[3].Response);
            Assert.Equal(OrganizerId, byUser[3].InvitedBy);
            Assert.Equal(Now.UtcDateTime, byUser[3].InvitedAt);
            Assert.Equal(3, list.Count);
        }

        [Fact]
        public async Task AddParticipants_SkipsPeopleAlreadyInvited_KeepingTheirFlagAndResponse()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r => r.Participants = new() { new() { UserId = 4, IsRequired = true } });
            meeting.Participants.Single(p => p.UserId == 4).Response = ParticipantResponse.Accepted;

            await service.AddParticipantsAsync(meeting.Id, OrganizerId, false, AddRequest(isRequired: false, users: new[] { 4, 4 }, departments: new[] { 10 }));

            var guest = meeting.Participants.Single(p => p.UserId == 4);
            Assert.True(guest.IsRequired);
            Assert.Equal(ParticipantResponse.Accepted, guest.Response);
            Assert.Equal(1, meeting.Participants.Count(p => p.UserId == 4));
        }

        [Fact]
        public async Task AddParticipants_DepartmentInviteSkipsInactiveMembers()
        {
            var (_, service, meeting) = await CreateMeetingAsync();

            await service.AddParticipantsAsync(meeting.Id, OrganizerId, false, AddRequest(departments: new[] { 10 }));

            Assert.DoesNotContain(meeting.Participants, p => p.UserId == 7);
            Assert.Contains(meeting.Participants, p => p.UserId == 4);
        }

        [Fact]
        public async Task AddParticipants_ChairAndAdminMayInviteFreely()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r => r.ChairId = 2);

            await service.AddParticipantsAsync(meeting.Id, 2, false, AddRequest(isRequired: true, users: new[] { 3 }));
            await service.AddParticipantsAsync(meeting.Id, 99, true, AddRequest(isRequired: true, users: new[] { 4 }));

            Assert.True(meeting.Participants.Single(p => p.UserId == 3).IsRequired);
            Assert.True(meeting.Participants.Single(p => p.UserId == 4).IsRequired);
        }

        [Fact]
        public async Task AddParticipants_SecretaryAndGuests_CanInviteOnlyOptionalPeople_WhenTheFlagIsOn()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r =>
            {
                r.SecretaryId = 3;
                r.GuestsCanInviteOthers = true;
                r.Participants = new() { new() { UserId = 4 } };
            });

            await service.AddParticipantsAsync(meeting.Id, 3, false, AddRequest(users: new[] { 6 }));
            await service.AddParticipantsAsync(meeting.Id, 4, false, AddRequest(departments: new[] { 11 }));
            var required = await Assert.ThrowsAsync<AppException>(() =>
                service.AddParticipantsAsync(meeting.Id, 4, false, AddRequest(isRequired: true, users: new[] { 2 })));

            Assert.False(meeting.Participants.Single(p => p.UserId == 6).IsRequired);
            Assert.Equal(3, meeting.Participants.Single(p => p.UserId == 6).InvitedBy);
            Assert.Equal(ErrorCodes.ValidationError, required.Code);
            Assert.DoesNotContain(meeting.Participants, p => p.UserId == 2);
        }

        [Fact]
        public async Task AddParticipants_Forbidden_WhenGuestInvitesAreOff_OrTheGuestDeclined_AndStrangersAreNotFound()
        {
            var (_, offService, off) = await CreateMeetingAsync(r =>
            {
                r.GuestsCanInviteOthers = false;
                r.SecretaryId = 3;
                r.Participants = new() { new() { UserId = 4 } };
            });
            var (_, onService, on) = await CreateMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });
            on.Participants.Single(p => p.UserId == 4).Response = ParticipantResponse.Declined;

            var secretary = await Assert.ThrowsAsync<AppException>(() => offService.AddParticipantsAsync(off.Id, 3, false, AddRequest(users: new[] { 6 })));
            var guest = await Assert.ThrowsAsync<AppException>(() => offService.AddParticipantsAsync(off.Id, 4, false, AddRequest(users: new[] { 6 })));
            var declined = await Assert.ThrowsAsync<AppException>(() => onService.AddParticipantsAsync(on.Id, 4, false, AddRequest(users: new[] { 6 })));
            var stranger = await Assert.ThrowsAsync<AppException>(() => onService.AddParticipantsAsync(on.Id, 6, false, AddRequest(users: new[] { 3 })));

            Assert.Equal(ErrorCodes.Forbidden, secretary.Code);
            Assert.Equal(ErrorCodes.Forbidden, guest.Code);
            Assert.Equal(ErrorCodes.Forbidden, declined.Code);
            Assert.Equal(ErrorCodes.NotFound, stranger.Code);
        }

        [Theory]
        [InlineData(MeetingStatus.Draft, true)]
        [InlineData(MeetingStatus.Scheduled, true)]
        [InlineData(MeetingStatus.InProgress, true)]
        [InlineData(MeetingStatus.Closed, false)]
        [InlineData(MeetingStatus.Cancelled, false)]
        public async Task AddParticipants_AllowedUntilTheMeetingIsClosedOrCancelled(MeetingStatus status, bool allowed)
        {
            var (_, service, meeting) = await CreateMeetingAsync();
            meeting.Status = status;

            if (allowed)
            {
                await service.AddParticipantsAsync(meeting.Id, OrganizerId, false, AddRequest(users: new[] { 4 }));
                Assert.Contains(meeting.Participants, p => p.UserId == 4);
            }
            else
            {
                var exception = await Assert.ThrowsAsync<AppException>(() => service.AddParticipantsAsync(meeting.Id, OrganizerId, false, AddRequest(users: new[] { 4 })));
                Assert.Equal(ErrorCodes.MeetingNotEditable, exception.Code);
                Assert.DoesNotContain(meeting.Participants, p => p.UserId == 4);
            }
        }

        [Fact]
        public async Task AddParticipants_RejectsInactiveUnknownAndEmptyRequests()
        {
            var (_, service, meeting) = await CreateMeetingAsync();

            var inactive = await Assert.ThrowsAsync<AppException>(() => service.AddParticipantsAsync(meeting.Id, OrganizerId, false, AddRequest(users: new[] { 4, 5 })));
            var unknownUser = await Assert.ThrowsAsync<AppException>(() => service.AddParticipantsAsync(meeting.Id, OrganizerId, false, AddRequest(users: new[] { 99 })));
            var unknownDepartment = await Assert.ThrowsAsync<AppException>(() => service.AddParticipantsAsync(meeting.Id, OrganizerId, false, AddRequest(departments: new[] { 99 })));
            var empty = await Assert.ThrowsAsync<AppException>(() => service.AddParticipantsAsync(meeting.Id, OrganizerId, false, AddRequest()));

            Assert.Equal(ErrorCodes.UserInactive, inactive.Code);
            Assert.Equal(new[] { 5 }, Assert.IsType<int[]>(inactive.Extensions["userIds"]));
            Assert.Equal(ErrorCodes.ValidationError, unknownUser.Code);
            Assert.Equal(ErrorCodes.ValidationError, unknownDepartment.Code);
            Assert.Equal(ErrorCodes.ValidationError, empty.Code);
            Assert.DoesNotContain(meeting.Participants, p => p.UserId == 4);
        }

        [Fact]
        public async Task AddParticipants_RejectsGoingOver500People()
        {
            var (repository, service, meeting) = await CreateMeetingAsync();
            for (var id = 100; id < 100 + 500; id++)
            {
                repository.Users.Add(new AppUser { Id = id, FullName = $"U{id}", IsActive = true });
            }
            var bulk = AddRequest(users: Enumerable.Range(100, 499).ToArray());
            bulk.IgnoreWarnings = true;
            await service.AddParticipantsAsync(meeting.Id, OrganizerId, false, bulk);

            var exception = await Assert.ThrowsAsync<AppException>(() =>
                service.AddParticipantsAsync(meeting.Id, OrganizerId, false, AddRequest(users: new[] { 599, 4 })));

            Assert.Equal(ErrorCodes.TooManyParticipants, exception.Code);
            Assert.Equal(500, meeting.Participants.Count);
        }

        [Fact]
        public async Task RemoveParticipant_ByOrganizerChairOrAdmin_RemovesThemAndClearsTheirAgendaItems()
        {
            foreach (var (userId, isAdmin) in new[] { (OrganizerId, false), (2, false), (99, true) })
            {
                var (repository, service, meeting) = await CreateMeetingAsync(r =>
                {
                    r.ChairId = 2;
                    r.Participants = new() { new() { UserId = 4 } };
                    r.AgendaItems = new() { new() { Title = "Báo cáo", PresenterId = 4 }, new() { Title = "Khác" } };
                });

                await service.RemoveParticipantAsync(meeting.Id, userId, isAdmin, 4);

                Assert.DoesNotContain(meeting.Participants, p => p.UserId == 4);
                Assert.All(meeting.AgendaItems, a => Assert.Null(a.PresenterId));
            }
        }

        [Fact]
        public async Task RemoveParticipant_CannotRemoveOrganizerChairOrSecretary()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r => { r.ChairId = 2; r.SecretaryId = 3; });

            var organizer = await Assert.ThrowsAsync<AppException>(() => service.RemoveParticipantAsync(meeting.Id, OrganizerId, false, OrganizerId));
            var chair = await Assert.ThrowsAsync<AppException>(() => service.RemoveParticipantAsync(meeting.Id, OrganizerId, false, 2));
            var secretary = await Assert.ThrowsAsync<AppException>(() => service.RemoveParticipantAsync(meeting.Id, OrganizerId, false, 3));

            Assert.All(new[] { organizer, chair, secretary }, e => Assert.Equal(ErrorCodes.CannotRemoveKeyParticipant, e.Code));
            Assert.Equal(3, meeting.Participants.Count);
        }

        [Fact]
        public async Task RemoveParticipant_Permissions_AndMissingParticipant()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r =>
            {
                r.SecretaryId = 3;
                r.Participants = new() { new() { UserId = 4 }, new() { UserId = 6 } };
            });

            var secretary = await Assert.ThrowsAsync<AppException>(() => service.RemoveParticipantAsync(meeting.Id, 3, false, 6));
            var guest = await Assert.ThrowsAsync<AppException>(() => service.RemoveParticipantAsync(meeting.Id, 4, false, 6));
            var stranger = await Assert.ThrowsAsync<AppException>(() => service.RemoveParticipantAsync(meeting.Id, 99, false, 6));
            var notAParticipant = await Assert.ThrowsAsync<AppException>(() => service.RemoveParticipantAsync(meeting.Id, OrganizerId, false, 2));
            var unknownMeeting = await Assert.ThrowsAsync<AppException>(() => service.RemoveParticipantAsync(999, OrganizerId, false, 6));

            Assert.Equal(ErrorCodes.Forbidden, secretary.Code);
            Assert.Equal(ErrorCodes.Forbidden, guest.Code);
            Assert.Equal(ErrorCodes.NotFound, stranger.Code);
            Assert.Equal(ErrorCodes.NotFound, notAParticipant.Code);
            Assert.Equal(ErrorCodes.NotFound, unknownMeeting.Code);
            Assert.Contains(meeting.Participants, p => p.UserId == 6);
        }

        [Theory]
        [InlineData(MeetingStatus.Draft, true)]
        [InlineData(MeetingStatus.Scheduled, true)]
        [InlineData(MeetingStatus.InProgress, false)]
        [InlineData(MeetingStatus.Closed, false)]
        [InlineData(MeetingStatus.Cancelled, false)]
        public async Task RemoveParticipant_OnlyWhileDraftOrScheduled(MeetingStatus status, bool allowed)
        {
            var (_, service, meeting) = await CreateMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });
            meeting.Status = status;

            if (allowed)
            {
                await service.RemoveParticipantAsync(meeting.Id, OrganizerId, false, 4);
                Assert.DoesNotContain(meeting.Participants, p => p.UserId == 4);
            }
            else
            {
                var exception = await Assert.ThrowsAsync<AppException>(() => service.RemoveParticipantAsync(meeting.Id, OrganizerId, false, 4));
                Assert.Equal(ErrorCodes.MeetingNotEditable, exception.Code);
                Assert.Contains(meeting.Participants, p => p.UserId == 4);
            }
        }

        [Fact]
        public async Task GetAgendaItems_AreOrderedBySortOrder_AndOnlyVisibleToThoseWhoCanSeeTheMeeting()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r =>
            {
                r.Participants = new() { new() { UserId = 4 } };
                r.AgendaItems = new() { new() { Title = "Một" }, new() { Title = "Hai" }, new() { Title = "Ba" } };
            });
            meeting.AgendaItems.Single(a => a.Title == "Một").SortOrder = 2.5;

            var items = await service.GetAgendaItemsAsync(meeting.Id, 4, false);
            var stranger = await Assert.ThrowsAsync<AppException>(() => service.GetAgendaItemsAsync(meeting.Id, 6, false));

            Assert.Equal(new[] { "Hai", "Một", "Ba" }, items.Select(a => a.Title));
            Assert.Equal(ErrorCodes.NotFound, stranger.Code);
        }

        [Fact]
        public async Task AddAgendaItem_AppendsAfterTheLastItem_WithPresenterName()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r =>
            {
                r.Participants = new() { new() { UserId = 4 } };
                r.AgendaItems = new() { new() { Title = "Một" }, new() { Title = "Hai" } };
            });

            var added = await service.AddAgendaItemAsync(meeting.Id, OrganizerId, false, new MeetingAgendaItemInputDTO { Title = "Ba", PresenterId = 4 });

            Assert.Equal("Ba", added.Title);
            Assert.Equal(3, added.SortOrder);
            Assert.Equal("Người dự", added.PresenterName);
            Assert.False(added.IsDiscussed);
            Assert.Equal(3, meeting.AgendaItems.Count);
        }

        [Fact]
        public async Task AddAgendaItem_FirstItemStartsAtOne()
        {
            var (_, service, meeting) = await CreateMeetingAsync();

            var added = await service.AddAgendaItemAsync(meeting.Id, OrganizerId, false, new MeetingAgendaItemInputDTO { Title = "Đầu tiên" });

            Assert.Equal(1, added.SortOrder);
            Assert.Null(added.PresenterName);
        }

        [Fact]
        public async Task AddAgendaItem_OrganizerChairSecretaryAndAdminMay_OtherParticipantsMayNot()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r =>
            {
                r.ChairId = 2;
                r.SecretaryId = 3;
                r.Participants = new() { new() { UserId = 4 } };
            });
            var input = new MeetingAgendaItemInputDTO { Title = "Mục" };

            await service.AddAgendaItemAsync(meeting.Id, OrganizerId, false, input);
            await service.AddAgendaItemAsync(meeting.Id, 2, false, input);
            await service.AddAgendaItemAsync(meeting.Id, 3, false, input);
            await service.AddAgendaItemAsync(meeting.Id, 99, true, input);
            var guest = await Assert.ThrowsAsync<AppException>(() => service.AddAgendaItemAsync(meeting.Id, 4, false, input));
            var stranger = await Assert.ThrowsAsync<AppException>(() => service.AddAgendaItemAsync(meeting.Id, 6, false, input));

            Assert.Equal(4, meeting.AgendaItems.Count);
            Assert.Equal(ErrorCodes.Forbidden, guest.Code);
            Assert.Equal(ErrorCodes.NotFound, stranger.Code);
        }

        [Theory]
        [InlineData(MeetingStatus.Draft, true)]
        [InlineData(MeetingStatus.Scheduled, true)]
        [InlineData(MeetingStatus.InProgress, true)]
        [InlineData(MeetingStatus.Closed, false)]
        [InlineData(MeetingStatus.Cancelled, false)]
        public async Task AgendaEdits_AllowedUntilTheMeetingIsClosedOrCancelled(MeetingStatus status, bool allowed)
        {
            var (_, service, meeting) = await CreateMeetingAsync(r => r.AgendaItems = new() { new() { Title = "Mục" } });
            meeting.Status = status;
            var itemId = meeting.AgendaItems.Single().Id;
            var update = new UpdateAgendaItemRequestDTO { Title = "Mới" };

            if (allowed)
            {
                await service.AddAgendaItemAsync(meeting.Id, OrganizerId, false, new MeetingAgendaItemInputDTO { Title = "Thêm" });
                await service.UpdateAgendaItemAsync(meeting.Id, itemId, OrganizerId, false, update);
                await service.DeleteAgendaItemAsync(meeting.Id, itemId, OrganizerId, false);
                Assert.Single(meeting.AgendaItems);
            }
            else
            {
                var add = await Assert.ThrowsAsync<AppException>(() => service.AddAgendaItemAsync(meeting.Id, OrganizerId, false, new MeetingAgendaItemInputDTO { Title = "Thêm" }));
                var edit = await Assert.ThrowsAsync<AppException>(() => service.UpdateAgendaItemAsync(meeting.Id, itemId, OrganizerId, false, update));
                var delete = await Assert.ThrowsAsync<AppException>(() => service.DeleteAgendaItemAsync(meeting.Id, itemId, OrganizerId, false));
                Assert.All(new[] { add, edit, delete }, e => Assert.Equal(ErrorCodes.MeetingNotEditable, e.Code));
                Assert.Equal("Mục", meeting.AgendaItems.Single().Title);
            }
        }

        [Fact]
        public async Task AddAndUpdateAgendaItem_PresenterMustBeAParticipant()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r => r.AgendaItems = new() { new() { Title = "Mục" } });
            var itemId = meeting.AgendaItems.Single().Id;

            var add = await Assert.ThrowsAsync<AppException>(() => service.AddAgendaItemAsync(meeting.Id, OrganizerId, false, new MeetingAgendaItemInputDTO { Title = "X", PresenterId = 6 }));
            var update = await Assert.ThrowsAsync<AppException>(() => service.UpdateAgendaItemAsync(meeting.Id, itemId, OrganizerId, false, new UpdateAgendaItemRequestDTO { Title = "X", PresenterId = 6 }));

            Assert.Equal(ErrorCodes.ValidationError, add.Code);
            Assert.Equal(ErrorCodes.ValidationError, update.Code);
            Assert.Single(meeting.AgendaItems);
        }

        [Fact]
        public async Task UpdateAgendaItem_ChangesTitlePresenterAndOrder_AndKeepsTheRestWhenOmitted()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r =>
            {
                r.Participants = new() { new() { UserId = 4 } };
                r.AgendaItems = new() { new() { Title = "Một", PresenterId = 4 }, new() { Title = "Hai" } };
            });
            var first = meeting.AgendaItems.First(a => a.Title == "Một");

            var changed = await service.UpdateAgendaItemAsync(meeting.Id, first.Id, OrganizerId, false,
                new UpdateAgendaItemRequestDTO { Title = "  Một (sửa)  ", PresenterId = null, SortOrder = 1.5 });
            var untouched = await service.UpdateAgendaItemAsync(meeting.Id, first.Id, OrganizerId, false,
                new UpdateAgendaItemRequestDTO { Title = "Một (sửa)", PresenterId = 4 });

            Assert.Equal("Một (sửa)", changed.Title);
            Assert.Null(changed.PresenterId);
            Assert.Equal(1.5, changed.SortOrder);
            Assert.Equal(1.5, untouched.SortOrder);
            Assert.Equal(4, untouched.PresenterId);
            Assert.False(untouched.IsDiscussed);
        }

        [Fact]
        public async Task UpdateAgendaItem_RejectsNonFiniteOrder()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r => r.AgendaItems = new() { new() { Title = "Mục" } });
            var itemId = meeting.AgendaItems.Single().Id;

            var exception = await Assert.ThrowsAsync<AppException>(() => service.UpdateAgendaItemAsync(
                meeting.Id, itemId, OrganizerId, false, new UpdateAgendaItemRequestDTO { Title = "Mục", SortOrder = double.PositiveInfinity }));

            Assert.Equal(ErrorCodes.ValidationError, exception.Code);
        }

        [Fact]
        public async Task UpdateAgendaItem_MarkingDiscussed_OnlyChairOrSecretary_AndOnlyWhileInProgress()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r =>
            {
                r.ChairId = 2;
                r.SecretaryId = 3;
                r.AgendaItems = new() { new() { Title = "Một" }, new() { Title = "Hai" }, new() { Title = "Ba" } };
            });
            meeting.Status = MeetingStatus.InProgress;
            var ids = meeting.AgendaItems.Select(a => a.Id).ToList();
            UpdateAgendaItemRequestDTO Mark(string title, bool discussed) => new() { Title = title, IsDiscussed = discussed };

            var byChair = await service.UpdateAgendaItemAsync(meeting.Id, ids[0], 2, false, Mark("Một", true));
            var bySecretary = await service.UpdateAgendaItemAsync(meeting.Id, ids[1], 3, false, Mark("Hai", true));
            var byOrganizer = await Assert.ThrowsAsync<AppException>(() => service.UpdateAgendaItemAsync(meeting.Id, ids[2], OrganizerId, false, Mark("Ba", true)));
            var byAdmin = await Assert.ThrowsAsync<AppException>(() => service.UpdateAgendaItemAsync(meeting.Id, ids[2], 99, true, Mark("Ba", true)));
            // Chủ trì bỏ đánh dấu lại được
            var unmarked = await service.UpdateAgendaItemAsync(meeting.Id, ids[0], 2, false, Mark("Một", false));

            Assert.True(byChair.IsDiscussed);
            Assert.True(bySecretary.IsDiscussed);
            Assert.Equal(ErrorCodes.Forbidden, byOrganizer.Code);
            Assert.Equal(ErrorCodes.Forbidden, byAdmin.Code);
            Assert.False(unmarked.IsDiscussed);
        }

        [Fact]
        public async Task UpdateAgendaItem_MarkingDiscussedBeforeTheMeetingStarts_IsRefused_ButEditingTheTitleIsNot()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r =>
            {
                r.ChairId = 2;
                r.AgendaItems = new() { new() { Title = "Mục" } };
            });
            var itemId = meeting.AgendaItems.Single().Id;

            var early = await Assert.ThrowsAsync<AppException>(() => service.UpdateAgendaItemAsync(
                meeting.Id, itemId, OrganizerId, false, new UpdateAgendaItemRequestDTO { Title = "Mục", IsDiscussed = true }));
            // Người tổ chức gửi lại đúng giá trị hiện tại thì không tính là đổi đánh dấu
            var same = await service.UpdateAgendaItemAsync(meeting.Id, itemId, OrganizerId, false,
                new UpdateAgendaItemRequestDTO { Title = "Mục (sửa)", IsDiscussed = false });

            Assert.Equal(ErrorCodes.Forbidden, early.Code);
            Assert.Equal("Mục (sửa)", same.Title);
        }

        [Fact]
        public async Task UpdateAgendaItem_ChairMarkingDiscussedBeforeTheMeetingStarts_Gets409()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r =>
            {
                r.ChairId = 2;
                r.AgendaItems = new() { new() { Title = "Mục" } };
            });
            var itemId = meeting.AgendaItems.Single().Id;

            var exception = await Assert.ThrowsAsync<AppException>(() => service.UpdateAgendaItemAsync(
                meeting.Id, itemId, 2, false, new UpdateAgendaItemRequestDTO { Title = "Mục", IsDiscussed = true }));

            Assert.Equal(ErrorCodes.MeetingNotEditable, exception.Code);
            Assert.False(meeting.AgendaItems.Single().IsDiscussed);
        }

        [Fact]
        public async Task AgendaItem_UnknownOrFromAnotherMeeting_IsNotFound()
        {
            var repository = NewRepository();
            var service = NewService(repository);
            await service.CreateAsync(OrganizerId, Request(r => r.AgendaItems = new() { new() { Title = "Của họp 1" } }));
            await service.CreateAsync(OrganizerId, Request(r => { r.StartTime = Start.AddDays(1); r.EndTime = Start.AddDays(1).AddHours(1); }));
            var first = repository.Meetings[0];
            var second = repository.Meetings[1];
            var foreignItemId = first.AgendaItems.Single().Id;

            var update = await Assert.ThrowsAsync<AppException>(() => service.UpdateAgendaItemAsync(second.Id, foreignItemId, OrganizerId, false, new UpdateAgendaItemRequestDTO { Title = "X" }));
            var delete = await Assert.ThrowsAsync<AppException>(() => service.DeleteAgendaItemAsync(second.Id, 9999, OrganizerId, false));
            var meeting = await Assert.ThrowsAsync<AppException>(() => service.DeleteAgendaItemAsync(999, foreignItemId, OrganizerId, false));

            Assert.All(new[] { update, delete, meeting }, e => Assert.Equal(ErrorCodes.NotFound, e.Code));
            Assert.Single(first.AgendaItems);
        }

        [Fact]
        public async Task DeleteAgendaItem_RemovesOnlyThatItem_ForSecretaryButNotForOtherParticipants()
        {
            var (_, service, meeting) = await CreateMeetingAsync(r =>
            {
                r.SecretaryId = 3;
                r.Participants = new() { new() { UserId = 4 } };
                r.AgendaItems = new() { new() { Title = "Một" }, new() { Title = "Hai" } };
            });
            var firstId = meeting.AgendaItems.First(a => a.Title == "Một").Id;

            var guest = await Assert.ThrowsAsync<AppException>(() => service.DeleteAgendaItemAsync(meeting.Id, firstId, 4, false));
            await service.DeleteAgendaItemAsync(meeting.Id, firstId, 3, false);

            Assert.Equal(ErrorCodes.Forbidden, guest.Code);
            Assert.Equal("Hai", meeting.AgendaItems.Single().Title);
        }

        private static UpdateAttendanceRequestDTO MarkAttendance(params (int UserId, Attendance Value)[] items) => new()
        {
            Items = items.Select(i => new AttendanceItemDTO { UserId = i.UserId, Attendance = i.Value }).ToList()
        };

        private static async Task<(FakeMeetingRepository Repository, MeetingService Service, Meeting Meeting)> CreateInProgressMeetingAsync()
        {
            var created = await CreateMeetingAsync(r =>
            {
                r.ChairId = 2;
                r.SecretaryId = 3;
                r.Participants = new() { new() { UserId = 4 }, new() { UserId = 6 } };
            });
            created.Meeting.Status = MeetingStatus.InProgress;
            return created;
        }

        [Fact]
        public async Task Attendance_ChairAndSecretaryCanMarkPresentAndAbsent_AndChangeItAgain()
        {
            var (_, service, meeting) = await CreateInProgressMeetingAsync();

            var byChair = await service.UpdateAttendanceAsync(meeting.Id, 2, false,
                MarkAttendance((4, MeetingAttendance.Present), (6, MeetingAttendance.Absent)));
            var bySecretary = await service.UpdateAttendanceAsync(meeting.Id, 3, false, MarkAttendance((6, MeetingAttendance.Present)));

            Assert.Equal(MeetingAttendance.Present, byChair.Single(p => p.UserId == 4).Attendance);
            Assert.Equal(MeetingAttendance.Absent, byChair.Single(p => p.UserId == 6).Attendance);
            Assert.Equal(MeetingAttendance.Present, bySecretary.Single(p => p.UserId == 6).Attendance);
            Assert.Equal(MeetingAttendance.Unknown, bySecretary.Single(p => p.UserId == OrganizerId).Attendance);
        }

        [Fact]
        public async Task Attendance_OrganizerAdminAndGuests_AreForbidden_StrangersNotFound()
        {
            var (_, service, meeting) = await CreateInProgressMeetingAsync();
            var request = MarkAttendance((4, MeetingAttendance.Present));

            var organizer = await Assert.ThrowsAsync<AppException>(() => service.UpdateAttendanceAsync(meeting.Id, OrganizerId, false, request));
            var admin = await Assert.ThrowsAsync<AppException>(() => service.UpdateAttendanceAsync(meeting.Id, 99, true, request));
            var guest = await Assert.ThrowsAsync<AppException>(() => service.UpdateAttendanceAsync(meeting.Id, 4, false, request));
            var stranger = await Assert.ThrowsAsync<AppException>(() => service.UpdateAttendanceAsync(meeting.Id, 5, false, request));
            var unknown = await Assert.ThrowsAsync<AppException>(() => service.UpdateAttendanceAsync(999, 2, false, request));

            Assert.All(new[] { organizer, admin, guest }, e => Assert.Equal(ErrorCodes.Forbidden, e.Code));
            Assert.Equal(ErrorCodes.NotFound, stranger.Code);
            Assert.Equal(ErrorCodes.NotFound, unknown.Code);
            Assert.Equal(MeetingAttendance.Unknown, meeting.Participants.Single(p => p.UserId == 4).Attendance);
        }

        [Fact]
        public async Task Attendance_OrganizerWhoIsAlsoTheChair_MayMark()
        {
            var created = await CreateMeetingAsync();
            created.Meeting.Status = MeetingStatus.InProgress;

            await created.Service.UpdateAttendanceAsync(created.Meeting.Id, OrganizerId, false, MarkAttendance((OrganizerId, MeetingAttendance.Present)));

            Assert.Equal(MeetingAttendance.Present, created.Meeting.Participants.Single(p => p.UserId == OrganizerId).Attendance);
        }

        [Theory]
        [InlineData(MeetingStatus.Draft)]
        [InlineData(MeetingStatus.Scheduled)]
        [InlineData(MeetingStatus.Closed)]
        [InlineData(MeetingStatus.Cancelled)]
        public async Task Attendance_OnlyWhileTheMeetingIsInProgress(MeetingStatus status)
        {
            var (_, service, meeting) = await CreateInProgressMeetingAsync();
            meeting.Status = status;

            var exception = await Assert.ThrowsAsync<AppException>(() =>
                service.UpdateAttendanceAsync(meeting.Id, 2, false, MarkAttendance((4, MeetingAttendance.Present))));

            Assert.Equal(ErrorCodes.MeetingNotEditable, exception.Code);
            Assert.Equal(MeetingAttendance.Unknown, meeting.Participants.Single(p => p.UserId == 4).Attendance);
        }

        [Fact]
        public async Task Attendance_ReopeningUnlocksEditing()
        {
            var (_, service, meeting) = await CreateInProgressMeetingAsync();
            await service.UpdateAttendanceAsync(meeting.Id, 2, false, MarkAttendance((4, MeetingAttendance.Present)));
            meeting.Status = MeetingStatus.Closed;
            var locked = await Assert.ThrowsAsync<AppException>(() => service.UpdateAttendanceAsync(meeting.Id, 2, false, MarkAttendance((4, MeetingAttendance.Absent))));
            meeting.Status = MeetingStatus.InProgress;

            var reopened = await service.UpdateAttendanceAsync(meeting.Id, 2, false, MarkAttendance((4, MeetingAttendance.Absent)));

            Assert.Equal(ErrorCodes.MeetingNotEditable, locked.Code);
            Assert.Equal(MeetingAttendance.Absent, reopened.Single(p => p.UserId == 4).Attendance);
        }

        [Fact]
        public async Task Attendance_IsAllOrNothing_WhenOnePersonIsNotAParticipantOrListedTwice()
        {
            var (_, service, meeting) = await CreateInProgressMeetingAsync();

            var notParticipant = await Assert.ThrowsAsync<AppException>(() => service.UpdateAttendanceAsync(meeting.Id, 2, false,
                MarkAttendance((4, MeetingAttendance.Present), (5, MeetingAttendance.Present))));
            var duplicate = await Assert.ThrowsAsync<AppException>(() => service.UpdateAttendanceAsync(meeting.Id, 2, false,
                MarkAttendance((4, MeetingAttendance.Present), (4, MeetingAttendance.Absent))));

            Assert.Equal(ErrorCodes.ValidationError, notParticipant.Code);
            Assert.Equal(ErrorCodes.ValidationError, duplicate.Code);
            Assert.All(meeting.Participants, p => Assert.Equal(MeetingAttendance.Unknown, p.Attendance));
        }

        private static BusyParticipant Busy(int userId, int startHour = 9) =>
            new(userId, new DateTime(2026, 10, 13, startHour, 0, 0, DateTimeKind.Utc), new DateTime(2026, 10, 13, startHour + 1, 30, 0, DateTimeKind.Utc));

        private static List<MeetingWarningDTO> Warnings(AppException exception) =>
            Assert.IsType<List<MeetingWarningDTO>>(exception.Extensions["warnings"]);

        [Fact]
        public async Task Create_WithoutWarnings_Saves()
        {
            var repository = NewRepository();
            var service = NewService(repository);

            var result = await service.CreateAsync(OrganizerId, Request(r => r.Participants = new() { new() { UserId = 4 } }));

            Assert.Equal(MeetingStatus.Scheduled, result.Meeting.Status);
        }

        [Fact]
        public async Task Create_BusyParticipant_Returns409WithWarningAndSavesNothing()
        {
            var repository = NewRepository();
            repository.BusyParticipants.Add(Busy(4));
            var service = NewService(repository);

            var exception = await Fail(service, Request(r => r.Participants = new() { new() { UserId = 4 } }));

            Assert.Equal(ErrorCodes.MeetingWarnings, exception.Code);
            var warning = Assert.Single(Warnings(exception));
            Assert.Equal(MeetingWarningCodes.ParticipantBusy, warning.Code);
            Assert.Equal(4, warning.UserId);
            Assert.Equal("Người dự", warning.FullName);
            Assert.Equal(new DateTime(2026, 10, 13, 9, 0, 0, DateTimeKind.Utc), warning.ConflictStart);
            Assert.Equal(new DateTime(2026, 10, 13, 10, 30, 0, DateTimeKind.Utc), warning.ConflictEnd);
            Assert.Null(warning.Capacity);
            Assert.Empty(repository.Meetings);
        }

        [Fact]
        public async Task Create_BusyParticipant_IsSavedWhenIgnoreWarningsIsTrue()
        {
            var repository = NewRepository();
            repository.BusyParticipants.Add(Busy(4));
            var service = NewService(repository);

            var result = await service.CreateAsync(OrganizerId, Request(r =>
            {
                r.Participants = new() { new() { UserId = 4 } };
                r.IgnoreWarnings = true;
            }));

            Assert.Equal(MeetingStatus.Scheduled, result.Meeting.Status);
            Assert.Single(repository.Meetings);
        }

        [Fact]
        public async Task Create_MoreParticipantsThanTheRoomHolds_WarnsCapacityExceeded()
        {
            var repository = NewRepository();
            for (var id = 100; id < 107; id++)
            {
                repository.Users.Add(new AppUser { Id = id, FullName = $"U{id}", IsActive = true });
            }
            var service = NewService(repository);
            var crowded = Request(r => r.Participants = Enumerable.Range(100, 6).Select(id => new MeetingParticipantInputDTO { UserId = id }).ToList());

            // Phòng S1 chứa 6 người; cộng người tổ chức là 7
            var exception = await Fail(service, crowded);

            var warning = Assert.Single(Warnings(exception));
            Assert.Equal(MeetingWarningCodes.CapacityExceeded, warning.Code);
            Assert.Equal(6, warning.Capacity);
            Assert.Equal(7, warning.ParticipantCount);
            Assert.Null(warning.UserId);

            crowded.IgnoreWarnings = true;
            Assert.Equal(MeetingStatus.Scheduled, (await service.CreateAsync(OrganizerId, crowded)).Meeting.Status);
        }

        [Fact]
        public async Task Create_ExactlyAtCapacity_DoesNotWarn()
        {
            var repository = NewRepository();
            for (var id = 100; id < 105; id++)
            {
                repository.Users.Add(new AppUser { Id = id, FullName = $"U{id}", IsActive = true });
            }
            var service = NewService(repository);

            // 5 người cộng người tổ chức = 6 = sức chứa phòng S1
            var result = await service.CreateAsync(OrganizerId, Request(r =>
                r.Participants = Enumerable.Range(100, 5).Select(id => new MeetingParticipantInputDTO { UserId = id }).ToList()));

            Assert.Equal(MeetingStatus.Scheduled, result.Meeting.Status);
        }

        [Fact]
        public async Task Create_BothWarningsAreReportedTogether_BusyFirst()
        {
            var repository = NewRepository();
            for (var id = 100; id < 107; id++)
            {
                repository.Users.Add(new AppUser { Id = id, FullName = $"U{id}", IsActive = true });
            }
            repository.BusyParticipants.Add(Busy(100));
            repository.BusyParticipants.Add(Busy(101, startHour: 8));
            var service = NewService(repository);

            var exception = await Fail(service, Request(r =>
                r.Participants = Enumerable.Range(100, 6).Select(id => new MeetingParticipantInputDTO { UserId = id }).ToList()));

            var warnings = Warnings(exception);
            Assert.Equal(new[] { MeetingWarningCodes.ParticipantBusy, MeetingWarningCodes.ParticipantBusy, MeetingWarningCodes.CapacityExceeded },
                warnings.Select(w => w.Code));
        }

        [Fact]
        public async Task Create_Draft_SkipsWarningsEntirely()
        {
            var repository = NewRepository();
            repository.BusyParticipants.Add(Busy(4));
            var service = NewService(repository);

            var result = await service.CreateAsync(OrganizerId, Request(r =>
            {
                r.SaveAsDraft = true;
                r.Participants = new() { new() { UserId = 4 } };
            }));

            Assert.Equal(MeetingStatus.Draft, result.Meeting.Status);
            Assert.Equal(0, repository.BusyQueries);
        }

        [Fact]
        public async Task Create_RoomConflictTakesPrecedenceOverWarnings()
        {
            var repository = NewRepository();
            repository.ConflictingRoomIds.Add(1);
            repository.BusyParticipants.Add(Busy(4));
            var service = NewService(repository);

            var exception = await Fail(service, Request(r => r.Participants = new() { new() { UserId = 4 } }));

            Assert.Equal(ErrorCodes.RoomConflict, exception.Code);
        }

        [Fact]
        public async Task Create_ChecksBusyForEveryoneInvitedIncludingKeyPeople()
        {
            var repository = NewRepository();
            var service = NewService(repository);

            await service.CreateAsync(OrganizerId, Request(r =>
            {
                r.ChairId = 2;
                r.SecretaryId = 3;
                r.Participants = new() { new() { UserId = 4 } };
            }));

            Assert.Equal(new[] { 1, 2, 3, 4 }, repository.LastBusyQueryUserIds.OrderBy(id => id));
            Assert.Null(repository.LastBusyExcludeId);
        }

        [Fact]
        public async Task Check_ReportsConflictSuggestionsAndWarnings_WithoutSavingOrLocking()
        {
            var repository = NewRepository();
            repository.ConflictingRoomIds.Add(1);
            repository.BusyParticipants.Add(Busy(4));
            repository.LockedRoomId = null;
            var service = NewService(repository);

            var result = await service.CheckAsync(OrganizerId, Request(r => r.Participants = new() { new() { UserId = 4 } }));

            Assert.True(result.RoomConflict);
            Assert.Equal("Phòng M1", Assert.Single(result.SuggestedRooms).Name);
            Assert.Equal(MeetingWarningCodes.ParticipantBusy, Assert.Single(result.Warnings).Code);
            Assert.Empty(repository.Meetings);
            Assert.Null(repository.LockedRoomId);
        }

        [Fact]
        public async Task Check_WithNothingWrong_ReturnsAnEmptyResult()
        {
            var service = NewService(NewRepository());

            var result = await service.CheckAsync(OrganizerId, Request());

            Assert.False(result.RoomConflict);
            Assert.Empty(result.Warnings);
            Assert.Empty(result.SuggestedRooms);
        }

        [Fact]
        public async Task Check_Draft_ReportsNothing_AndInvalidDataStillFails()
        {
            var repository = NewRepository();
            repository.ConflictingRoomIds.Add(1);
            repository.BusyParticipants.Add(Busy(4));
            var service = NewService(repository);

            var draft = await service.CheckAsync(OrganizerId, Request(r =>
            {
                r.SaveAsDraft = true;
                r.Participants = new() { new() { UserId = 4 } };
            }));
            var invalid = await Assert.ThrowsAsync<AppException>(() => service.CheckAsync(OrganizerId, Request(r => r.StartTime = Now.AddHours(-1))));

            Assert.False(draft.RoomConflict);
            Assert.Empty(draft.Warnings);
            Assert.Equal(ErrorCodes.ValidationError, invalid.Code);
        }

        [Fact]
        public async Task Publish_WithWarnings_Returns409AndStaysDraft_ButIgnoreWarningsPublishes()
        {
            var (repository, service, meeting) = await CreateMeetingAsync(r =>
            {
                r.SaveAsDraft = true;
                r.Participants = new() { new() { UserId = 4 } };
            });
            repository.BusyParticipants.Add(Busy(4));

            var exception = await FailPublish(service, meeting);
            var statusAfterFailure = meeting.Status;
            var published = await service.PublishAsync(meeting.Id, OrganizerId, false, meeting.RowVersion, ignoreWarnings: true);

            Assert.Equal(ErrorCodes.MeetingWarnings, exception.Code);
            Assert.Equal(MeetingWarningCodes.ParticipantBusy, Assert.Single(Warnings(exception)).Code);
            Assert.Equal(MeetingStatus.Draft, statusAfterFailure);
            Assert.Equal(MeetingStatus.Scheduled, published.Meeting.Status);
        }

        [Fact]
        public async Task Publish_ExcludesTheMeetingItselfAndSkipsDeclinedParticipants_WhenLookingForBusyPeople()
        {
            var (repository, service, meeting) = await CreateMeetingAsync(r =>
            {
                r.SaveAsDraft = true;
                r.Participants = new() { new() { UserId = 4 }, new() { UserId = 6 } };
            });
            meeting.Participants.Single(p => p.UserId == 6).Response = ParticipantResponse.Declined;

            await Publish(service, meeting);

            Assert.Equal(meeting.Id, repository.LastBusyExcludeId);
            Assert.DoesNotContain(6, repository.LastBusyQueryUserIds);
            Assert.Contains(4, repository.LastBusyQueryUserIds);
        }

        [Fact]
        public async Task Update_ChangingTime_WithBusyParticipant_Returns409AndSavesNothing_ButIgnoreWarningsSaves()
        {
            var (repository, service, meeting) = await CreateMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });
            repository.BusyParticipants.Add(Busy(4));
            var moved = UpdateRequest(r => { r.StartTime = Start.AddHours(1); r.EndTime = Start.AddHours(2); });
            var originalStart = meeting.StartTime;

            var exception = await FailUpdate(service, meeting, moved);
            var saved = repository.SaveCount;
            moved.IgnoreWarnings = true;
            await Update(service, meeting, moved);

            Assert.Equal(ErrorCodes.MeetingWarnings, exception.Code);
            var warning = Assert.Single(Warnings(exception));
            Assert.Equal(MeetingWarningCodes.ParticipantBusy, warning.Code);
            Assert.Equal(4, warning.UserId);
            Assert.NotEqual(originalStart, meeting.StartTime);
            Assert.True(repository.SaveCount > saved);
        }

        [Fact]
        public async Task Update_ChangingTime_ChecksEveryoneAndExcludesTheMeetingItself()
        {
            var (repository, service, meeting) = await CreateMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });

            await Update(service, meeting, UpdateRequest(r => { r.StartTime = Start.AddHours(1); r.EndTime = Start.AddHours(2); }));

            Assert.Equal(new[] { 1, 4 }, repository.LastBusyQueryUserIds.OrderBy(id => id));
            Assert.Equal(meeting.Id, repository.LastBusyExcludeId);
        }

        [Fact]
        public async Task Update_ChangingRoomToASmallerOne_WarnsCapacityExceeded()
        {
            var repository = NewRepository();
            for (var id = 100; id < 107; id++)
            {
                repository.Users.Add(new AppUser { Id = id, FullName = $"U{id}", IsActive = true });
            }
            var service = NewService(repository);
            await service.CreateAsync(OrganizerId, Request(r =>
            {
                r.RoomId = 2;
                r.Participants = Enumerable.Range(100, 6).Select(id => new MeetingParticipantInputDTO { UserId = id }).ToList();
            }));
            var meeting = repository.Meetings.Single();
            repository.BusyQueries = 0;

            // Chỉ đổi phòng sang S1 (6 chỗ) trong khi có 7 người: không cần kiểm tra ai đang bận
            var exception = await FailUpdate(service, meeting, UpdateRequest(r => r.RoomId = 1));

            var warning = Assert.Single(Warnings(exception));
            Assert.Equal(MeetingWarningCodes.CapacityExceeded, warning.Code);
            Assert.Equal(6, warning.Capacity);
            Assert.Equal(7, warning.ParticipantCount);
            Assert.Empty(repository.LastBusyQueryUserIds);
        }

        [Fact]
        public async Task Update_NewChair_IsCheckedForBeingBusy_ButTheExistingPeopleAreNot()
        {
            var (repository, service, meeting) = await CreateMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });
            repository.BusyParticipants.Add(Busy(2));
            repository.BusyParticipants.Add(Busy(4));

            var exception = await FailUpdate(service, meeting, UpdateRequest(r => r.ChairId = 2));

            var warning = Assert.Single(Warnings(exception));
            Assert.Equal(2, warning.UserId);
            Assert.Equal(new[] { 2 }, repository.LastBusyQueryUserIds);
        }

        [Fact]
        public async Task Update_WithoutChangingTimeRoomOrPeople_DoesNotCheckWarnings()
        {
            var (repository, service, meeting) = await CreateMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });
            repository.BusyParticipants.Add(Busy(4));
            repository.BusyQueries = 0;

            await Update(service, meeting, UpdateRequest(r => r.Description = "Bổ sung mô tả"));

            Assert.Equal(0, repository.BusyQueries);
        }

        [Fact]
        public async Task Update_OfADraft_SkipsWarnings()
        {
            var (repository, service, meeting) = await CreateMeetingAsync(r => { r.SaveAsDraft = true; r.Participants = new() { new() { UserId = 4 } }; });
            repository.BusyParticipants.Add(Busy(4));

            await Update(service, meeting, UpdateRequest(r => { r.StartTime = Start.AddHours(1); r.EndTime = Start.AddHours(2); }));

            Assert.Equal(0, repository.BusyQueries);
        }

        [Fact]
        public async Task AddParticipants_BusyPerson_Returns409AndAddsNobody_ButIgnoreWarningsAdds()
        {
            var (repository, service, meeting) = await CreateMeetingAsync();
            repository.BusyParticipants.Add(Busy(4));
            var saved = repository.SaveCount;

            var exception = await Assert.ThrowsAsync<AppException>(() =>
                service.AddParticipantsAsync(meeting.Id, OrganizerId, false, AddRequest(users: new[] { 4 })));
            Assert.Equal(saved, repository.SaveCount);
            var request = AddRequest(users: new[] { 4 });
            request.IgnoreWarnings = true;
            await service.AddParticipantsAsync(meeting.Id, OrganizerId, false, request);

            Assert.Equal(ErrorCodes.MeetingWarnings, exception.Code);
            Assert.Equal(4, Assert.Single(Warnings(exception)).UserId);
            Assert.Contains(meeting.Participants, p => p.UserId == 4);
        }

        [Fact]
        public async Task AddParticipants_OnlyChecksTheNewPeople_AndSkipsDrafts()
        {
            var (repository, service, meeting) = await CreateMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });
            repository.BusyParticipants.Add(Busy(4));

            await service.AddParticipantsAsync(meeting.Id, OrganizerId, false, AddRequest(users: new[] { 3 }));
            var queried = repository.LastBusyQueryUserIds.ToList();
            meeting.Status = MeetingStatus.Draft;
            repository.BusyQueries = 0;
            await service.AddParticipantsAsync(meeting.Id, OrganizerId, false, AddRequest(users: new[] { 6 }));

            Assert.Equal(new[] { 3 }, queried);
            Assert.Equal(0, repository.BusyQueries);
        }

        [Fact]
        public async Task AddParticipants_BeyondTheRoomCapacity_WarnsCapacityExceeded()
        {
            var repository = NewRepository();
            for (var id = 100; id < 105; id++)
            {
                repository.Users.Add(new AppUser { Id = id, FullName = $"U{id}", IsActive = true });
            }
            var service = NewService(repository);
            await service.CreateAsync(OrganizerId, Request(r =>
                r.Participants = Enumerable.Range(100, 5).Select(id => new MeetingParticipantInputDTO { UserId = id }).ToList()));
            var meeting = repository.Meetings.Single();

            var exception = await Assert.ThrowsAsync<AppException>(() =>
                service.AddParticipantsAsync(meeting.Id, OrganizerId, false, AddRequest(users: new[] { 4 })));

            var warning = Assert.Single(Warnings(exception));
            Assert.Equal(MeetingWarningCodes.CapacityExceeded, warning.Code);
            Assert.Equal(7, warning.ParticipantCount);
        }

        private static async Task<(MeetingService Service, RecordingNotificationService Notifications, Meeting Meeting)> CreateNotifyingMeetingAsync(
            Action<CreateMeetingRequestDTO>? change = null)
        {
            var repository = NewRepository();
            var notifications = new RecordingNotificationService();
            var service = NewService(repository, notifications);
            await service.CreateAsync(OrganizerId, Request(change));
            notifications.Entries.Clear();
            return (service, notifications, repository.Meetings.Single());
        }

        [Fact]
        public async Task Notify_Create_InvitesEveryParticipant_AndLinksToTheMeeting()
        {
            var repository = NewRepository();
            var notifications = new RecordingNotificationService();
            var service = NewService(repository, notifications);

            await service.CreateAsync(OrganizerId, Request(r => r.Participants = new() { new() { UserId = 4 } }));

            var meeting = repository.Meetings.Single();
            var entry = Assert.Single(notifications.Entries);
            Assert.Equal(NotificationTypes.MeetingInvited, entry.Type);
            Assert.Equal(new[] { 1, 4 }, entry.RecipientIds.OrderBy(id => id));
            Assert.Equal(OrganizerId, entry.ActorId);
            Assert.Equal("Meeting", entry.EntityType);
            Assert.Equal(meeting.Id, entry.EntityId);
            Assert.Equal($"/Meetings/Details/{meeting.Id}", entry.Link);
        }

        [Fact]
        public async Task Notify_Create_AsDraft_SendsNothing()
        {
            var repository = NewRepository();
            var notifications = new RecordingNotificationService();
            var service = NewService(repository, notifications);

            await service.CreateAsync(OrganizerId, Request(r => { r.SaveAsDraft = true; r.Participants = new() { new() { UserId = 4 } }; }));

            Assert.Empty(notifications.Entries);
        }

        [Fact]
        public async Task Notify_Publish_InvitesEveryParticipant()
        {
            var (service, notifications, meeting) = await CreateNotifyingMeetingAsync(r => { r.SaveAsDraft = true; r.Participants = new() { new() { UserId = 4 } }; });

            await Publish(service, meeting);

            var entry = Assert.Single(notifications.Entries);
            Assert.Equal(NotificationTypes.MeetingInvited, entry.Type);
            Assert.Equal(new[] { 1, 4 }, entry.RecipientIds.OrderBy(id => id));
        }

        [Fact]
        public async Task Notify_Update_SendsMeetingUpdatedToExistingParticipants()
        {
            var (service, notifications, meeting) = await CreateNotifyingMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });

            await Update(service, meeting, UpdateRequest(r => r.Title = "Họp giao ban tuần"));

            var entry = Assert.Single(notifications.Entries);
            Assert.Equal(NotificationTypes.MeetingUpdated, entry.Type);
            Assert.Equal(new[] { 1, 4 }, entry.RecipientIds.OrderBy(id => id));
            Assert.Equal(OrganizerId, entry.ActorId);
        }

        [Fact]
        public async Task Notify_Update_WithNothingChanged_SendsNothing()
        {
            var (service, notifications, meeting) = await CreateNotifyingMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });

            await Update(service, meeting, UpdateRequest(r => r.Title = "Họp giao ban"));

            Assert.Empty(notifications.Entries);
        }

        [Fact]
        public async Task Notify_Update_NewChair_GetsInvitationInsteadOfUpdate()
        {
            var (service, notifications, meeting) = await CreateNotifyingMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });

            await Update(service, meeting, UpdateRequest(r => r.ChairId = 2));

            var invited = Assert.Single(notifications.Entries, e => e.Type == NotificationTypes.MeetingInvited);
            var updated = Assert.Single(notifications.Entries, e => e.Type == NotificationTypes.MeetingUpdated);
            Assert.Equal(new[] { 2 }, invited.RecipientIds);
            Assert.DoesNotContain(2, updated.RecipientIds);
            Assert.Contains(4, updated.RecipientIds);
        }

        [Fact]
        public async Task Notify_Update_OfADraft_SendsNothing()
        {
            var (service, notifications, meeting) = await CreateNotifyingMeetingAsync(r => { r.SaveAsDraft = true; r.Participants = new() { new() { UserId = 4 } }; });

            await Update(service, meeting, UpdateRequest(r => r.Title = "Tiêu đề khác"));

            Assert.Empty(notifications.Entries);
        }

        [Fact]
        public async Task Notify_AddParticipants_ByTheOrganizer_InvitesOnlyTheNewPeople()
        {
            var (service, notifications, meeting) = await CreateNotifyingMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });

            await service.AddParticipantsAsync(meeting.Id, OrganizerId, false, AddRequest(users: new[] { 3, 4 }));

            var entry = Assert.Single(notifications.Entries);
            Assert.Equal(NotificationTypes.MeetingInvited, entry.Type);
            Assert.Equal(new[] { 3 }, entry.RecipientIds);
        }

        [Fact]
        public async Task Notify_AddParticipants_ByAGuest_AlsoTellsTheOrganizer()
        {
            var (service, notifications, meeting) = await CreateNotifyingMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });

            await service.AddParticipantsAsync(meeting.Id, 4, false, AddRequest(users: new[] { 6 }));

            var invited = Assert.Single(notifications.Entries, e => e.Type == NotificationTypes.MeetingInvited);
            var guestAdded = Assert.Single(notifications.Entries, e => e.Type == NotificationTypes.MeetingGuestAdded);
            Assert.Equal(new[] { 6 }, invited.RecipientIds);
            Assert.Equal(new[] { OrganizerId }, guestAdded.RecipientIds);
            Assert.Equal(4, guestAdded.ActorId);
            Assert.Contains("Người dự", guestAdded.Message);
        }

        [Fact]
        public async Task Notify_AddParticipants_ToADraft_SendsNothing()
        {
            var (service, notifications, meeting) = await CreateNotifyingMeetingAsync(r => r.SaveAsDraft = true);

            await service.AddParticipantsAsync(meeting.Id, OrganizerId, false, AddRequest(users: new[] { 3 }));

            Assert.Empty(notifications.Entries);
        }

        [Fact]
        public async Task Notify_RemoveParticipant_TellsThePersonRemoved_OnlyWhenScheduled()
        {
            var (service, notifications, meeting) = await CreateNotifyingMeetingAsync(r => r.Participants = new() { new() { UserId = 4 }, new() { UserId = 6 } });

            await service.RemoveParticipantAsync(meeting.Id, OrganizerId, false, 4);
            var scheduled = notifications.Entries.ToList();
            meeting.Status = MeetingStatus.Draft;
            notifications.Entries.Clear();
            await service.RemoveParticipantAsync(meeting.Id, OrganizerId, false, 6);

            var entry = Assert.Single(scheduled);
            Assert.Equal(NotificationTypes.MeetingRemoved, entry.Type);
            Assert.Equal(new[] { 4 }, entry.RecipientIds);
            Assert.Empty(notifications.Entries);
        }

        [Fact]
        public async Task Notify_Respond_RequiredParticipantDeclines_TellsTheOrganizerOnce()
        {
            var (service, notifications, meeting) = await CreateNotifyingMeetingAsync(r => r.Participants = new() { new() { UserId = 4, IsRequired = true } });

            await service.RespondAsync(meeting.Id, 4, false, Respond(ParticipantResponse.Declined, "Bận"));
            await service.RespondAsync(meeting.Id, 4, false, Respond(ParticipantResponse.Declined, "Vẫn bận"));

            var entry = Assert.Single(notifications.Entries);
            Assert.Equal(NotificationTypes.MeetingDeclined, entry.Type);
            Assert.Equal(new[] { OrganizerId }, entry.RecipientIds);
            Assert.Equal(4, entry.ActorId);
            Assert.Contains("Bận", entry.Message);
        }

        [Fact]
        public async Task Notify_Respond_OptionalParticipantDeclines_SendsNothing()
        {
            var (service, notifications, meeting) = await CreateNotifyingMeetingAsync(r => r.Participants = new() { new() { UserId = 4, IsRequired = false } });

            await service.RespondAsync(meeting.Id, 4, false, Respond(ParticipantResponse.Declined));
            await service.RespondAsync(meeting.Id, 4, false, Respond(ParticipantResponse.Accepted));

            Assert.Empty(notifications.Entries);
        }

        [Fact]
        public async Task Notify_Cancel_TellsEveryParticipantWithTheReason()
        {
            var (service, notifications, meeting) = await CreateNotifyingMeetingAsync(r => r.Participants = new() { new() { UserId = 4 } });

            await service.CancelAsync(meeting.Id, OrganizerId, false, meeting.RowVersion, new CancelMeetingRequestDTO { Reason = "Trùng lịch công tác" });

            var entry = Assert.Single(notifications.Entries);
            Assert.Equal(NotificationTypes.MeetingCancelled, entry.Type);
            Assert.Equal(new[] { 1, 4 }, entry.RecipientIds.OrderBy(id => id));
            Assert.Contains("Trùng lịch công tác", entry.Message);
        }

        [Fact]
        public async Task Notify_Close_TellsOnlyThoseWhoAcceptedOrWerePresent()
        {
            var repository = NewRepository();
            var notifications = new RecordingNotificationService();
            var service = NewService(repository, notifications);
            await service.CreateAsync(OrganizerId, Request(r => r.Participants = new() { new() { UserId = 4 }, new() { UserId = 6 }, new() { UserId = 3 } }));
            var meeting = repository.Meetings.Single();
            meeting.StartTime = Now.AddHours(1).UtcDateTime;
            meeting.EndTime = Now.AddHours(2).UtcDateTime;
            await service.RespondAsync(meeting.Id, 4, false, Respond(ParticipantResponse.Accepted));
            await service.StartAsync(meeting.Id, OrganizerId, false, meeting.RowVersion);
            meeting.Participants.Single(p => p.UserId == 6).Attendance = MeetingAttendance.Present;
            notifications.Entries.Clear();

            await service.CloseAsync(meeting.Id, OrganizerId, false, meeting.RowVersion);

            var entry = Assert.Single(notifications.Entries);
            Assert.Equal(NotificationTypes.MeetingClosed, entry.Type);
            Assert.Equal(new[] { 1, 4, 6 }, entry.RecipientIds.OrderBy(id => id));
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

        private class FakeMeetingRepository : IMeetingRepository
        {
            private readonly List<Room> _rooms;

            public FakeMeetingRepository(List<AppUser> users, List<Room> rooms)
            {
                Users = users;
                _rooms = rooms;
            }

            private int _lastAgendaItemId;

            public List<BusyParticipant> BusyParticipants { get; } = new();
            public int BusyQueries { get; set; }
            public int SaveCount { get; private set; }
            public IReadOnlyCollection<int> LastBusyQueryUserIds { get; private set; } = Array.Empty<int>();
            public int? LastBusyExcludeId { get; private set; }

            public List<AppUser> Users { get; }
            public List<Meeting> Meetings { get; } = new();
            public HashSet<int> ConflictingRoomIds { get; } = new();
            public int? LockedRoomId { get; set; }
            public List<Room> Rooms => _rooms;
            public int? LastConflictExcludeId { get; private set; }
            public bool FailNextSaveWithConcurrency { get; set; }
            public int ConflictChecks { get; private set; }
            public int? LastSuggestionMinCapacity { get; private set; }
            public MeetingSearchCriteria? LastCriteria { get; private set; }
            public List<MeetingListRow> Rows { get; } = new();

            public Task<(List<MeetingListRow> Items, int TotalItems)> SearchAsync(MeetingSearchCriteria criteria)
            {
                LastCriteria = criteria;
                return Task.FromResult((Rows.ToList(), Rows.Count));
            }

            public Task<Meeting?> GetByIdAsync(int id)
            {
                var meeting = Meetings.FirstOrDefault(m => m.Id == id);
                if (meeting != null)
                {
                    // Giống Include của EF
                    meeting.Room = _rooms.FirstOrDefault(r => r.Id == meeting.RoomId);
                    meeting.Organizer = Users.Single(u => u.Id == meeting.OrganizerId);
                    meeting.Chair = Users.Single(u => u.Id == meeting.ChairId);
                    meeting.Secretary = Users.FirstOrDefault(u => u.Id == meeting.SecretaryId);
                    foreach (var participant in meeting.Participants)
                    {
                        participant.User = Users.Single(u => u.Id == participant.UserId);
                    }
                    foreach (var item in meeting.AgendaItems)
                    {
                        item.Presenter = Users.FirstOrDefault(u => u.Id == item.PresenterId);
                    }
                }
                return Task.FromResult(meeting);
            }

            public Task<Room?> GetRoomAsync(int roomId) => Task.FromResult(_rooms.FirstOrDefault(r => r.Id == roomId));

            public Task<List<AppUser>> GetUsersByIdsAsync(IReadOnlyCollection<int> ids) =>
                Task.FromResult(Users.Where(u => ids.Contains(u.Id)).ToList());

            public Task<List<int>> GetExistingDepartmentIdsAsync(IReadOnlyCollection<int> ids) =>
                Task.FromResult(new[] { 10, 11 }.Where(ids.Contains).ToList());

            public Task<List<int>> GetActiveDepartmentMemberIdsAsync(IReadOnlyCollection<int> departmentIds) =>
                Task.FromResult(Users.Where(u => u.IsActive && u.DepartmentId != null && departmentIds.Contains(u.DepartmentId.Value))
                    .Select(u => u.Id).ToList());

            public Task<List<BusyParticipant>> FindBusyParticipantsAsync(IReadOnlyCollection<int> userIds, DateTime start, DateTime end, int? excludeMeetingId)
            {
                BusyQueries++;
                LastBusyQueryUserIds = userIds.ToList();
                LastBusyExcludeId = excludeMeetingId;
                return Task.FromResult(BusyParticipants.Where(b => userIds.Contains(b.UserId)).ToList());
            }

            public Task<Meeting?> GetTrackedByIdAsync(int id) => Task.FromResult(Meetings.FirstOrDefault(m => m.Id == id));

            public Task<bool> HasRoomConflictAsync(int roomId, DateTime start, DateTime end, int? excludeMeetingId = null)
            {
                ConflictChecks++;
                LastConflictExcludeId = excludeMeetingId;
                return Task.FromResult(ConflictingRoomIds.Contains(roomId));
            }

            public Task<List<Room>> FindAvailableRoomsAsync(DateTime start, DateTime end, int minCapacity, int limit)
            {
                LastSuggestionMinCapacity = minCapacity;
                return Task.FromResult(_rooms
                    .Where(r => r.IsActive && r.Capacity >= minCapacity && !ConflictingRoomIds.Contains(r.Id))
                    .OrderBy(r => r.Capacity).Take(limit).ToList());
            }

            public async Task<T> RunWithRoomLockAsync<T>(int? roomId, Func<Task<T>> action)
            {
                LockedRoomId = roomId;
                return await action();
            }

            public void Remove(Meeting meeting) => Meetings.Remove(meeting);

            public void RemoveAgendaItem(MeetingAgendaItem item)
            {
                foreach (var meeting in Meetings)
                {
                    meeting.AgendaItems.Remove(item);
                }
            }

            public void RemoveParticipant(MeetingParticipant participant)
            {
                foreach (var meeting in Meetings)
                {
                    meeting.Participants.Remove(participant);
                }
            }

            public void Add(Meeting meeting)
            {
                meeting.Id = Meetings.Count + 1;
                meeting.RowVersion = new byte[] { 0, 0, 0, 0, 0, 0, 0, (byte)meeting.Id };
                Meetings.Add(meeting);
            }

            public Task SaveChangesAsync()
            {
                SaveCount++;
                if (FailNextSaveWithConcurrency)
                {
                    FailNextSaveWithConcurrency = false;
                    throw new ConcurrencyConflictException();
                }
                foreach (var agendaItem in Meetings.SelectMany(m => m.AgendaItems).Where(a => a.Id == 0))
                {
                    agendaItem.Id = ++_lastAgendaItemId;
                }
                return Task.CompletedTask;
            }
        }
    }
}
