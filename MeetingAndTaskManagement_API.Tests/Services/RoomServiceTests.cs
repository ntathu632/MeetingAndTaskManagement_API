using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Rooms;
using MeetingAndTaskManagement_API.Services.Rooms;
using MeetingAndTaskManagement_Contracts.DTO.Rooms;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using MeetingAndTaskManagement_API.Tests.Services.System;

namespace MeetingAndTaskManagement_API.Tests.Services
{
    public class RoomServiceTests
    {
        private static readonly Equipment Projector = new() { Id = 1, Name = "Máy chiếu", IsActive = true };
        private static readonly Equipment Speaker = new() { Id = 2, Name = "Loa", IsActive = true };
        private static readonly Equipment OldBoard = new() { Id = 3, Name = "Bảng từ cũ", IsActive = false };

        private static FakeRoomRepository NewRepository()
        {
            var equipment = new List<Equipment> { Projector, Speaker, OldBoard };
            var rooms = new List<Room>
            {
                NewRoom(1, "Phòng S1", "Tầng trệt", 6, active: true),
                NewRoom(2, "Phòng M1", "Tầng 1", 15, active: true, Projector, Speaker),
                NewRoom(3, "Phòng L1", "Tầng 2", 30, active: true, Projector, OldBoard),
                NewRoom(4, "Phòng đóng cửa", null, 10, active: false)
            };
            return new FakeRoomRepository(rooms, equipment);
        }

        private static RoomService NewService(FakeRoomRepository repository, RecordingActivityLogService? activityLog = null) =>
            new(repository, TimeProvider.System, activityLog ?? new RecordingActivityLogService());

        private static Room NewRoom(int id, string name, string? location, int capacity, bool active, params Equipment[] equipment) => new()
        {
            Id = id,
            Name = name,
            Location = location,
            Capacity = capacity,
            IsActive = active,
            RoomEquipments = equipment.Select(e => new RoomEquipment { RoomId = id, EquipmentId = e.Id, Equipment = e }).ToList()
        };

        private static SaveRoomRequestDTO Request(string name = "Phòng mới", int capacity = 8, params int[] equipmentIds) => new()
        {
            Name = name,
            Location = "Tầng 3",
            Capacity = capacity,
            EquipmentIds = equipmentIds.ToList()
        };

        [Fact]
        public async Task GetList_ForNonAdmin_HidesInactiveRooms_EvenWhenAskedFor()
        {
            var service = NewService(NewRepository());

            var result = await service.GetListAsync(new RoomQueryDTO { IsActive = false }, isAdmin: false);

            Assert.Equal(3, result.TotalItems);
            Assert.DoesNotContain(result.Items, r => !r.IsActive);
        }

        [Fact]
        public async Task GetList_ForAdmin_CanFilterInactiveAndSeesAllByDefault()
        {
            var service = NewService(NewRepository());

            var all = await service.GetListAsync(new RoomQueryDTO(), isAdmin: true);
            var inactive = await service.GetListAsync(new RoomQueryDTO { IsActive = false }, isAdmin: true);

            Assert.Equal(4, all.TotalItems);
            Assert.Equal("Phòng đóng cửa", Assert.Single(inactive.Items).Name);
        }

        [Fact]
        public async Task GetList_FiltersByMinCapacityAndRequiredEquipment_AndSortsByCapacity()
        {
            var service = NewService(NewRepository());

            var byCapacity = await service.GetListAsync(new RoomQueryDTO { MinCapacity = 10, SortBy = "capacity" }, isAdmin: true);
            var byEquipment = await service.GetListAsync(new RoomQueryDTO { EquipmentIds = new() { 1, 2 } }, isAdmin: true);

            Assert.Equal(new[] { "Phòng đóng cửa", "Phòng M1", "Phòng L1" }, byCapacity.Items.Select(r => r.Name));
            Assert.Equal("Phòng M1", Assert.Single(byEquipment.Items).Name);
        }

        [Fact]
        public async Task GetList_ClampsPagingAndComputesTotalPages()
        {
            var service = NewService(NewRepository());

            var result = await service.GetListAsync(new RoomQueryDTO { Page = 0, PageSize = 3 }, isAdmin: true);

            Assert.Equal(1, result.Page);
            Assert.Equal(3, result.PageSize);
            Assert.Equal(2, result.TotalPages);
            Assert.Equal(3, result.Items.Count);
        }

        [Fact]
        public async Task Get_ReturnsRoomWithEquipment_IncludingInactiveEquipmentAlreadyAssigned()
        {
            var service = NewService(NewRepository());

            var room = await service.GetAsync(3, isAdmin: false);

            Assert.Equal(new[] { "Bảng từ cũ", "Máy chiếu" }, room.Equipment.Select(e => e.Name));
        }

        [Fact]
        public async Task Get_InactiveRoomIsNotFoundForNonAdmin_ButVisibleToAdmin()
        {
            var service = NewService(NewRepository());

            var exception = await Assert.ThrowsAsync<AppException>(() => service.GetAsync(4, isAdmin: false));
            var room = await service.GetAsync(4, isAdmin: true);
            var missing = await Assert.ThrowsAsync<AppException>(() => service.GetAsync(99, isAdmin: true));

            Assert.Equal(ErrorCodes.NotFound, exception.Code);
            Assert.False(room.IsActive);
            Assert.Equal(ErrorCodes.NotFound, missing.Code);
        }

        [Fact]
        public async Task Create_SavesRoomWithEquipment_AsActive()
        {
            var repository = NewRepository();
            var service = NewService(repository);

            var created = await service.CreateAsync(Request("Phòng XL", 60, 1, 2));

            Assert.True(created.IsActive);
            Assert.Equal(60, created.Capacity);
            Assert.Equal(new[] { "Loa", "Máy chiếu" }, created.Equipment.Select(e => e.Name));
            Assert.Equal(1, repository.SaveCount);
        }

        [Fact]
        public async Task Create_IgnoresDuplicateEquipmentIds()
        {
            var service = NewService(NewRepository());

            var created = await service.CreateAsync(Request("Phòng trùng id", 8, 1, 1, 1));

            Assert.Single(created.Equipment);
        }

        [Fact]
        public async Task Create_RejectsDuplicateNameIgnoringCase_EvenForInactiveRoom()
        {
            var repository = NewRepository();
            var service = NewService(repository);

            var active = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(Request("phòng m1")));
            var inactive = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(Request("Phòng đóng cửa")));

            Assert.Equal(ErrorCodes.RoomNameExists, active.Code);
            Assert.Equal(ErrorCodes.RoomNameExists, inactive.Code);
            Assert.Equal(0, repository.SaveCount);
        }

        [Fact]
        public async Task Create_RejectsUnknownOrInactiveEquipment()
        {
            var repository = NewRepository();
            var service = NewService(repository);

            var unknown = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(Request("Phòng A", 8, 99)));
            var inactive = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(Request("Phòng B", 8, 3)));

            Assert.Equal(ErrorCodes.ValidationError, unknown.Code);
            Assert.Equal(ErrorCodes.ValidationError, inactive.Code);
            Assert.Equal(0, repository.SaveCount);
        }

        [Fact]
        public async Task Update_ChangesFieldsAndReplacesEquipment()
        {
            var service = NewService(NewRepository());

            var updated = await service.UpdateAsync(2, Request("Phòng M1 mới", 18, 2));

            Assert.Equal("Phòng M1 mới", updated.Name);
            Assert.Equal(18, updated.Capacity);
            Assert.Equal("Loa", Assert.Single(updated.Equipment).Name);
        }

        [Fact]
        public async Task Update_KeepsInactiveEquipmentAlreadyAssigned_ButRejectsAddingInactiveOne()
        {
            var service = NewService(NewRepository());

            var kept = await service.UpdateAsync(3, Request("Phòng L1", 30, 1, 3));
            var rejected = await Assert.ThrowsAsync<AppException>(() => service.UpdateAsync(2, Request("Phòng M1", 15, 1, 3)));

            Assert.Equal(new[] { "Bảng từ cũ", "Máy chiếu" }, kept.Equipment.Select(e => e.Name));
            Assert.Equal(ErrorCodes.ValidationError, rejected.Code);
        }

        [Fact]
        public async Task Update_AllowsKeepingOwnName_RejectsAnotherRoomsName_AndThrowsNotFound()
        {
            var service = NewService(NewRepository());

            var sameName = await service.UpdateAsync(2, Request("Phòng M1", 15));
            var duplicate = await Assert.ThrowsAsync<AppException>(() => service.UpdateAsync(2, Request("Phòng L1", 15)));
            var missing = await Assert.ThrowsAsync<AppException>(() => service.UpdateAsync(99, Request("Phòng Z", 15)));

            Assert.Equal("Phòng M1", sameName.Name);
            Assert.Equal(ErrorCodes.RoomNameExists, duplicate.Code);
            Assert.Equal(ErrorCodes.NotFound, missing.Code);
        }

        [Fact]
        public async Task SetActive_DeactivatesAndReactivates_AndSkipsSaveWhenUnchanged()
        {
            var repository = NewRepository();
            var service = NewService(repository);

            var deactivated = await service.SetActiveAsync(2, isActive: false);
            var reactivated = await service.SetActiveAsync(2, isActive: true);
            await service.SetActiveAsync(2, isActive: true);

            Assert.False(deactivated.IsActive);
            Assert.True(reactivated.IsActive);
            Assert.Equal(2, repository.SaveCount);
        }

        [Fact]
        public async Task SetActive_ThrowsNotFoundForUnknownRoom()
        {
            var service = NewService(NewRepository());

            var exception = await Assert.ThrowsAsync<AppException>(() => service.SetActiveAsync(99, isActive: false));

            Assert.Equal(ErrorCodes.NotFound, exception.Code);
        }

        [Fact]
        public async Task Delete_MarksRoomAsSoftDeleted_AndThrowsNotFoundForUnknownRoom()
        {
            var repository = NewRepository();
            var service = NewService(repository);

            await service.DeleteAsync(1);
            var exception = await Assert.ThrowsAsync<AppException>(() => service.DeleteAsync(99));

            Assert.True((await repository.GetByIdAsync(1))!.IsDeleted);
            Assert.Equal(1, repository.SaveCount);
            Assert.Equal(ErrorCodes.NotFound, exception.Code);
        }

        [Fact]
        public async Task SetActive_DeactivatingRoomWithFutureMeetings_IsRejected_ButReactivatingIsAllowed()
        {
            var repository = NewRepository();
            repository.RoomsWithFutureMeetings.Add(2);
            repository.RoomsWithFutureMeetings.Add(4);
            var service = NewService(repository);

            var exception = await Assert.ThrowsAsync<AppException>(() => service.SetActiveAsync(2, isActive: false));
            var reactivated = await service.SetActiveAsync(4, isActive: true);

            Assert.Equal(ErrorCodes.RoomHasFutureMeetings, exception.Code);
            Assert.True((await repository.GetByIdAsync(2))!.IsActive);
            Assert.True(reactivated.IsActive);
        }

        [Fact]
        public async Task Delete_RoomThatWasEverUsed_IsRejected()
        {
            var repository = NewRepository();
            repository.RoomsWithAnyMeeting.Add(1);
            var service = NewService(repository);

            var exception = await Assert.ThrowsAsync<AppException>(() => service.DeleteAsync(1));

            Assert.Equal(ErrorCodes.RoomInUse, exception.Code);
            Assert.False((await repository.GetByIdAsync(1))!.IsDeleted);
            Assert.Equal(0, repository.SaveCount);
        }

        [Fact]
        public async Task Create_Deactivate_Delete_WriteActivityLogs_ButReactivateDoesNot()
        {
            var activityLog = new RecordingActivityLogService();
            var service = NewService(NewRepository(), activityLog);

            var created = await service.CreateAsync(Request("Phòng họp mới", 10));
            await service.SetActiveAsync(created.Id, isActive: false);
            await service.SetActiveAsync(created.Id, isActive: true);
            await service.DeleteAsync(created.Id);

            Assert.Equal(
                new[] { ActivityActions.RoomCreated, ActivityActions.RoomDeactivated, ActivityActions.RoomDeleted },
                activityLog.Entries.Select(e => e.Action));
            Assert.All(activityLog.Entries, e => Assert.Equal(created.Id, e.EntityId));
        }

        [Fact]
        public async Task Deactivate_WhenRejected_WritesNoActivityLog()
        {
            var repository = NewRepository();
            repository.RoomsWithFutureMeetings.Add(2);
            var activityLog = new RecordingActivityLogService();
            var service = NewService(repository, activityLog);

            await Assert.ThrowsAsync<AppException>(() => service.SetActiveAsync(2, isActive: false));

            Assert.Empty(activityLog.Entries);
        }

        // Giờ Việt Nam -> UTC
        private static DateTime Vn(int day, int hour, int minute = 0) =>
            DateTime.SpecifyKind(new DateTime(2026, 10, day, hour, minute, 0).AddHours(-7), DateTimeKind.Utc);

        private static Meeting NewMeeting(int id, int roomId, DateTime start, DateTime end, MeetingStatus status = MeetingStatus.Scheduled,
            bool isPrivate = false, int organizerId = 10, params int[] participantIds) => new()
        {
            Id = id,
            Title = $"Cuộc họp {id}",
            RoomId = roomId,
            StartTime = start,
            EndTime = end,
            Status = status,
            IsPrivate = isPrivate,
            OrganizerId = organizerId,
            Organizer = new AppUser { Id = organizerId, FullName = "Trần Minh Khoa" },
            Participants = participantIds.Select(p => new MeetingParticipant { MeetingId = id, UserId = p }).ToList()
        };

        [Fact]
        public async Task Schedule_ReturnsHoldingMeetingsInTheDateRange_UsingVietnamDays()
        {
            var repository = NewRepository();
            repository.Meetings.Add(NewMeeting(1, 2, Vn(12, 9), Vn(12, 10)));
            repository.Meetings.Add(NewMeeting(2, 2, Vn(13, 0), Vn(13, 1)));
            repository.Meetings.Add(NewMeeting(3, 2, Vn(14, 9), Vn(14, 10)));
            repository.Meetings.Add(NewMeeting(4, 2, Vn(12, 11), Vn(12, 12), MeetingStatus.Draft));
            repository.Meetings.Add(NewMeeting(5, 2, Vn(12, 13), Vn(12, 14), MeetingStatus.Cancelled));
            repository.Meetings.Add(NewMeeting(6, 1, Vn(12, 15), Vn(12, 16)));
            var service = NewService(repository);

            var result = await service.GetScheduleAsync(2, new RoomScheduleQueryDTO { From = new DateOnly(2026, 10, 12), To = new DateOnly(2026, 10, 13) }, 99, false);

            Assert.Equal(new[] { 1, 2 }, result.Select(i => i.MeetingId!.Value));
            Assert.Equal("Trần Minh Khoa", result[0].OrganizerName);
            Assert.Equal(MeetingStatus.Scheduled, result[0].Status);
        }

        [Fact]
        public async Task Schedule_PrivateMeeting_ShowsOnlyTimeAndBusyToPeopleWhoDoNotAttend()
        {
            var repository = NewRepository();
            repository.Meetings.Add(NewMeeting(1, 2, Vn(12, 9), Vn(12, 10), MeetingStatus.Scheduled, true, 10, 20));
            var service = NewService(repository);
            var query = new RoomScheduleQueryDTO { From = new DateOnly(2026, 10, 12), To = new DateOnly(2026, 10, 12) };

            var stranger = (await service.GetScheduleAsync(2, query, 99, false)).Single();
            var participant = (await service.GetScheduleAsync(2, query, 20, false)).Single();
            var organizer = (await service.GetScheduleAsync(2, query, 10, false)).Single();
            var admin = (await service.GetScheduleAsync(2, query, 1, true)).Single();

            Assert.True(stranger.Busy);
            Assert.Null(stranger.MeetingId);
            Assert.Null(stranger.Title);
            Assert.Null(stranger.OrganizerName);
            Assert.Equal(Vn(12, 9), stranger.Start);
            Assert.False(participant.Busy);
            Assert.Equal("Cuộc họp 1", participant.Title);
            Assert.Equal("Cuộc họp 1", organizer.Title);
            Assert.Equal("Cuộc họp 1", admin.Title);
        }

        [Theory]
        [InlineData(null, null)]
        [InlineData("2026-10-12", null)]
        [InlineData("2026-10-13", "2026-10-12")]
        [InlineData("2026-10-01", "2026-11-01")]
        public async Task Schedule_RejectsMissingReversedOrOver31DayRanges(string? from, string? to)
        {
            var service = NewService(NewRepository());
            var query = new RoomScheduleQueryDTO { From = from == null ? null : DateOnly.Parse(from), To = to == null ? null : DateOnly.Parse(to) };

            var exception = await Assert.ThrowsAsync<AppException>(() => service.GetScheduleAsync(2, query, 99, false));

            Assert.Equal(ErrorCodes.ValidationError, exception.Code);
        }

        [Fact]
        public async Task Schedule_Accepts31DaysExactly_AndHidesInactiveOrUnknownRoomsFromNonAdmins()
        {
            var service = NewService(NewRepository());
            var thirtyOne = new RoomScheduleQueryDTO { From = new DateOnly(2026, 10, 1), To = new DateOnly(2026, 10, 31) };

            var ok = await service.GetScheduleAsync(2, thirtyOne, 99, false);
            var inactive = await Assert.ThrowsAsync<AppException>(() => service.GetScheduleAsync(4, thirtyOne, 99, false));
            var unknown = await Assert.ThrowsAsync<AppException>(() => service.GetScheduleAsync(999, thirtyOne, 99, true));
            var adminSeesInactive = await service.GetScheduleAsync(4, thirtyOne, 1, true);

            Assert.Empty(ok);
            Assert.Equal(ErrorCodes.NotFound, inactive.Code);
            Assert.Equal(ErrorCodes.NotFound, unknown.Code);
            Assert.Empty(adminSeesInactive);
        }

        private static RoomAvailabilityQueryDTO Free(int startDay = 12, int startHour = 9, int endHour = 10, int? capacity = null, params int[] equipmentIds) => new()
        {
            Start = new DateTimeOffset(Vn(startDay, startHour)),
            End = new DateTimeOffset(Vn(startDay, endHour)),
            Capacity = capacity,
            EquipmentIds = equipmentIds.ToList()
        };

        [Fact]
        public async Task Available_ReturnsActiveFreeRooms_SmallestCapacityFirst_SkippingBusyOnes()
        {
            var repository = NewRepository();
            repository.Meetings.Add(NewMeeting(1, 1, Vn(12, 9), Vn(12, 10)));
            repository.Meetings.Add(NewMeeting(2, 3, Vn(12, 9, 30), Vn(12, 10, 30), MeetingStatus.Closed));
            repository.Meetings.Add(NewMeeting(3, 2, Vn(12, 9), Vn(12, 10), MeetingStatus.Cancelled));
            var service = NewService(repository);

            var result = await service.FindAvailableAsync(Free());

            Assert.Equal(new[] { "Phòng M1" }, result.Items.Select(r => r.Name));
        }

        [Fact]
        public async Task Available_BackToBackMeetingsDoNotConflict()
        {
            var repository = NewRepository();
            repository.Meetings.Add(NewMeeting(1, 1, Vn(12, 8), Vn(12, 9)));
            repository.Meetings.Add(NewMeeting(2, 1, Vn(12, 10), Vn(12, 11)));
            var service = NewService(repository);

            var result = await service.FindAvailableAsync(Free());

            Assert.Contains(result.Items, r => r.Name == "Phòng S1");
            Assert.DoesNotContain(result.Items, r => r.Name == "Phòng đóng cửa");
        }

        [Fact]
        public async Task Available_FiltersByCapacityAndEveryRequestedEquipment()
        {
            var service = NewService(NewRepository());

            var bigEnough = await service.FindAvailableAsync(Free(capacity: 20));
            var withBoth = await service.FindAvailableAsync(Free(equipmentIds: new[] { Projector.Id, Speaker.Id }));
            var projectorAndCapacity = await service.FindAvailableAsync(Free(capacity: 10, equipmentIds: new[] { Projector.Id }));

            Assert.Equal(new[] { "Phòng L1" }, bigEnough.Items.Select(r => r.Name));
            Assert.Equal(new[] { "Phòng M1" }, withBoth.Items.Select(r => r.Name));
            Assert.Equal(new[] { "Phòng M1", "Phòng L1" }, projectorAndCapacity.Items.Select(r => r.Name));
        }

        [Fact]
        public async Task Available_Pages()
        {
            var service = NewService(NewRepository());
            var query = Free();
            query.PageSize = 2;
            query.Page = 2;

            var result = await service.FindAvailableAsync(query);

            Assert.Equal(3, result.TotalItems);
            Assert.Equal(2, result.TotalPages);
            Assert.Equal(new[] { "Phòng L1" }, result.Items.Select(r => r.Name));
        }

        [Fact]
        public async Task Available_RejectsMissingReversedTooLongOrBadCapacity()
        {
            var service = NewService(NewRepository());
            var bad = new[]
            {
                new RoomAvailabilityQueryDTO(),
                new RoomAvailabilityQueryDTO { Start = new DateTimeOffset(Vn(12, 10)), End = new DateTimeOffset(Vn(12, 9)) },
                new RoomAvailabilityQueryDTO { Start = new DateTimeOffset(Vn(12, 9)), End = new DateTimeOffset(Vn(14, 9)) },
                Free(capacity: 0),
                Free(capacity: 501)
            };

            foreach (var query in bad)
            {
                var exception = await Assert.ThrowsAsync<AppException>(() => service.FindAvailableAsync(query));
                Assert.Equal(ErrorCodes.ValidationError, exception.Code);
            }
        }

        private class FakeRoomRepository : IRoomRepository
        {
            private readonly List<Room> _rooms;
            private readonly List<Equipment> _equipment;

            public FakeRoomRepository(List<Room> rooms, List<Equipment> equipment)
            {
                _rooms = rooms;
                _equipment = equipment;
            }

            public int SaveCount { get; private set; }
            public HashSet<int> RoomsWithFutureMeetings { get; } = new();
            public HashSet<int> RoomsWithAnyMeeting { get; } = new();

            public List<Meeting> Meetings { get; } = new();

            private static readonly MeetingStatus[] HoldingStatuses = { MeetingStatus.Scheduled, MeetingStatus.InProgress, MeetingStatus.Closed };

            public Task<List<Meeting>> GetScheduleAsync(int roomId, DateTime fromUtc, DateTime toUtc)
            {
                return Task.FromResult(Meetings
                    .Where(m => m.RoomId == roomId && HoldingStatuses.Contains(m.Status) && m.StartTime < toUtc && fromUtc < m.EndTime)
                    .OrderBy(m => m.StartTime).ToList());
            }

            public Task<(List<Room> Items, int TotalItems)> SearchAvailableAsync(DateTime startUtc, DateTime endUtc, int? minCapacity, List<int> equipmentIds, int page, int pageSize, string? location = null)
            {
                var query = _rooms.Where(r => r.IsActive
                    && !Meetings.Any(m => m.RoomId == r.Id && HoldingStatuses.Contains(m.Status) && m.StartTime < endUtc && startUtc < m.EndTime));
                if (minCapacity != null)
                {
                    query = query.Where(r => r.Capacity >= minCapacity);
                }
                foreach (var equipmentId in equipmentIds.Distinct())
                {
                    query = query.Where(r => r.RoomEquipments.Any(re => re.EquipmentId == equipmentId));
                }

                var filtered = query.ToList();
                var items = filtered.OrderBy(r => r.Capacity).ThenBy(r => r.Name).Skip((page - 1) * pageSize).Take(pageSize).ToList();
                return Task.FromResult((items, filtered.Count));
            }

            public Task<bool> HasFutureScheduledMeetingsAsync(int roomId, DateTime nowUtc)
            {
                return Task.FromResult(RoomsWithFutureMeetings.Contains(roomId));
            }

            public Task<bool> HasAnyMeetingAsync(int roomId)
            {
                return Task.FromResult(RoomsWithAnyMeeting.Contains(roomId));
            }

            public Task<(List<Room> Items, int TotalItems)> SearchAsync(RoomSearchCriteria criteria)
            {
                var query = _rooms.AsEnumerable();
                if (!string.IsNullOrWhiteSpace(criteria.Keyword))
                {
                    query = query.Where(r => r.Name.Contains(criteria.Keyword, StringComparison.CurrentCultureIgnoreCase));
                }
                if (criteria.IsActive != null)
                {
                    query = query.Where(r => r.IsActive == criteria.IsActive);
                }
                if (criteria.MinCapacity != null)
                {
                    query = query.Where(r => r.Capacity >= criteria.MinCapacity);
                }
                foreach (var equipmentId in criteria.EquipmentIds.Distinct())
                {
                    query = query.Where(r => r.RoomEquipments.Any(re => re.EquipmentId == equipmentId));
                }

                var filtered = query.ToList();
                var ordered = criteria.SortBy == RoomSortField.Capacity
                    ? filtered.OrderBy(r => r.Capacity).ThenBy(r => r.Name)
                    : filtered.OrderBy(r => r.Name);
                var items = ordered.Skip((criteria.Page - 1) * criteria.PageSize).Take(criteria.PageSize).ToList();
                return Task.FromResult((items, filtered.Count));
            }

            public Task<Room?> GetByIdAsync(int id)
            {
                return Task.FromResult(_rooms.FirstOrDefault(r => r.Id == id));
            }

            public Task<Room?> GetTrackedByIdAsync(int id)
            {
                return GetByIdAsync(id);
            }

            public Task<bool> NameExistsAsync(string name, int? excludeId)
            {
                return Task.FromResult(_rooms.Any(r =>
                    string.Equals(r.Name, name, StringComparison.CurrentCultureIgnoreCase)
                    && (excludeId == null || r.Id != excludeId)));
            }

            public Task<List<Equipment>> GetEquipmentByIdsAsync(List<int> ids)
            {
                return Task.FromResult(_equipment.Where(e => ids.Contains(e.Id)).ToList());
            }

            public void Add(Room room)
            {
                room.Id = _rooms.Max(r => r.Id) + 1;
                // Giống EF: khi lưu, các dòng RoomEquipment được nối với Equipment theo khóa ngoại
                foreach (var roomEquipment in room.RoomEquipments)
                {
                    roomEquipment.RoomId = room.Id;
                }
                _rooms.Add(room);
            }

            public void RemoveEquipment(RoomEquipment roomEquipment)
            {
                roomEquipment.Room?.RoomEquipments.Remove(roomEquipment);
                foreach (var room in _rooms)
                {
                    room.RoomEquipments.Remove(roomEquipment);
                }
            }

            public Task SaveChangesAsync()
            {
                // Giống EF: gán lại navigation Equipment cho các dòng mới thêm
                foreach (var roomEquipment in _rooms.SelectMany(r => r.RoomEquipments))
                {
                    roomEquipment.Equipment ??= _equipment.Single(e => e.Id == roomEquipment.EquipmentId);
                }
                SaveCount++;
                return Task.CompletedTask;
            }
        }
    }
}
