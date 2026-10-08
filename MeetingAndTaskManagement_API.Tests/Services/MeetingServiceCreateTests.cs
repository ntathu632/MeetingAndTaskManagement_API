using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Meetings;
using MeetingAndTaskManagement_API.Services.Meetings;
using MeetingAndTaskManagement_Contracts.DTO.Meetings;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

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

        private static MeetingService NewService(FakeMeetingRepository repository) =>
            new(repository, new FixedTimeProvider(Now));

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
            var lateEvening = new MeetingService(repository, new FixedTimeProvider(new DateTimeOffset(2026, 10, 12, 17, 30, 0, TimeSpan.Zero)));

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

            public void Add(Meeting meeting)
            {
                meeting.Id = Meetings.Count + 1;
                meeting.RowVersion = new byte[] { 0, 0, 0, 0, 0, 0, 0, (byte)meeting.Id };
                Meetings.Add(meeting);
            }

            public Task SaveChangesAsync()
            {
                if (FailNextSaveWithConcurrency)
                {
                    FailNextSaveWithConcurrency = false;
                    throw new ConcurrencyConflictException();
                }
                return Task.CompletedTask;
            }
        }
    }
}
