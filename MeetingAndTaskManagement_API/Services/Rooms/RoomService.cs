using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Rooms;
using MeetingAndTaskManagement_API.Services.System;
using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Rooms;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Rooms
{
    public class RoomService : IRoomService
    {
        private const string EntityType = "Room";

        private readonly IRoomRepository _roomRepository;
        private readonly TimeProvider _timeProvider;
        private readonly IActivityLogService _activityLogService;

        public RoomService(IRoomRepository roomRepository, TimeProvider timeProvider, IActivityLogService activityLogService)
        {
            _roomRepository = roomRepository;
            _timeProvider = timeProvider;
            _activityLogService = activityLogService;
        }

        // FR-ROOM-03: Member/Manager chỉ thấy phòng đang hoạt động (SRS 3A)
        public async Task<PagedResultDTO<RoomDTO>> GetListAsync(RoomQueryDTO query, bool isAdmin)
        {
            var page = query.Page < 1 ? 1 : query.Page;
            var pageSize = query.PageSize < 1 ? RoomQueryDTO.DefaultPageSize : Math.Min(query.PageSize, RoomQueryDTO.MaxPageSize);

            var criteria = new RoomSearchCriteria(
                query.Keyword,
                isAdmin ? query.IsActive : true,
                query.MinCapacity,
                query.EquipmentIds,
                string.Equals(query.SortBy, "capacity", StringComparison.OrdinalIgnoreCase) ? RoomSortField.Capacity : RoomSortField.Name,
                page,
                pageSize,
                query.Location);

            var (items, totalItems) = await _roomRepository.SearchAsync(criteria);
            return new PagedResultDTO<RoomDTO>
            {
                Items = items.Select(ToDTO).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                TotalPages = (int)Math.Ceiling(totalItems / (double)pageSize)
            };
        }

        // Không xem được thì 404 (SRS 3): với Member/Manager, phòng ngừng hoạt động coi như không tồn tại
        public async Task<RoomDTO> GetAsync(int id, bool isAdmin)
        {
            var room = await _roomRepository.GetByIdAsync(id);
            if (room == null || (!isAdmin && !room.IsActive))
            {
                throw new AppException(ErrorCodes.NotFound);
            }

            return ToDTO(room);
        }

        // FR-ROOM-03: lịch sử dụng phòng trong khoảng ngày (giờ Việt Nam, BR-GEN-01), tối đa 31 ngày.
        // Cuộc họp Riêng tư mà người xem không tham dự chỉ lộ thời gian và chữ "Bận" (BR-MTG-16); Admin vẫn xem được
        public async Task<List<RoomScheduleItemDTO>> GetScheduleAsync(int id, RoomScheduleQueryDTO query, int userId, bool isAdmin)
        {
            if (query.From == null || query.To == null)
            {
                throw new AppException(ErrorCodes.ValidationError, "Vui lòng chọn khoảng ngày cần xem");
            }
            var from = query.From.Value;
            var to = query.To.Value;
            if (to < from)
            {
                throw new AppException(ErrorCodes.ValidationError, "Ngày kết thúc không được trước ngày bắt đầu");
            }
            if (to.DayNumber - from.DayNumber + 1 > RoomScheduleQueryDTO.MaxDays)
            {
                throw new AppException(ErrorCodes.ValidationError, $"Chỉ xem được tối đa {RoomScheduleQueryDTO.MaxDays} ngày một lần");
            }

            var room = await _roomRepository.GetByIdAsync(id);
            if (room == null || (!isAdmin && !room.IsActive))
            {
                throw new AppException(ErrorCodes.NotFound);
            }

            var meetings = await _roomRepository.GetScheduleAsync(id, VietnamMidnightToUtc(from), VietnamMidnightToUtc(to.AddDays(1)));
            return meetings.Select(m =>
            {
                var canSee = isAdmin || !m.IsPrivate || m.OrganizerId == userId || m.Participants.Any(p => p.UserId == userId);
                return canSee
                    ? new RoomScheduleItemDTO
                    {
                        MeetingId = m.Id,
                        IsRoomBooking = m.IsRoomBooking,
                        Title = m.Title,
                        OrganizerName = m.Organizer.IsAnonymized ? "Người dùng đã xóa" : m.Organizer.FullName,
                        Status = m.Status,
                        Start = m.StartTime,
                        End = m.EndTime
                    }
                    : new RoomScheduleItemDTO { Start = m.StartTime, End = m.EndTime, Busy = true };
            }).ToList();
        }

        // FR-ROOM-04: phòng đang hoạt động, không trùng lịch (BR-MTG-02), đủ sức chứa và thiết bị, sức chứa tăng dần
        public async Task<PagedResultDTO<RoomDTO>> FindAvailableAsync(RoomAvailabilityQueryDTO query)
        {
            if (query.Start == null || query.End == null)
            {
                throw new AppException(ErrorCodes.ValidationError, "Vui lòng chọn thời gian bắt đầu và kết thúc");
            }
            var start = query.Start.Value.UtcDateTime;
            var end = query.End.Value.UtcDateTime;
            if (end <= start)
            {
                throw new AppException(ErrorCodes.ValidationError, "Thời gian kết thúc phải sau thời gian bắt đầu");
            }
            if (end - start > TimeSpan.FromHours(24))
            {
                throw new AppException(ErrorCodes.ValidationError, "Khung giờ tối đa 24 giờ");
            }
            if (query.Capacity is < 1 or > 500)
            {
                throw new AppException(ErrorCodes.ValidationError, "Số người tham dự từ 1 đến 500");
            }

            var page = query.Page < 1 ? 1 : query.Page;
            var pageSize = query.PageSize < 1 ? RoomAvailabilityQueryDTO.DefaultPageSize : Math.Min(query.PageSize, RoomAvailabilityQueryDTO.MaxPageSize);
            var (items, totalItems) = await _roomRepository.SearchAvailableAsync(start, end, query.Capacity, query.EquipmentIds, page, pageSize, query.Location);

            return new PagedResultDTO<RoomDTO>
            {
                Items = items.Select(ToDTO).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                TotalPages = (int)Math.Ceiling(totalItems / (double)pageSize)
            };
        }

        // Nửa đêm giờ Việt Nam của ngày đó, đổi sang UTC
        private static DateTime VietnamMidnightToUtc(DateOnly date)
        {
            return DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue) - TimeSpan.FromHours(7), DateTimeKind.Utc);
        }

        // FR-ROOM-01
        public async Task<RoomDTO> CreateAsync(SaveRoomRequestDTO request)
        {
            await EnsureNameAvailableAsync(request.Name, roomId: null);
            var equipmentIds = await ValidateEquipmentAsync(request.EquipmentIds, alreadyAssignedIds: new HashSet<int>());

            var room = new Room
            {
                Name = request.Name,
                Location = request.Location,
                Capacity = request.Capacity,
                ImageFile = request.ImageFile,
                RoomEquipments = equipmentIds.Select(id => new RoomEquipment { EquipmentId = id }).ToList()
            };
            _roomRepository.Add(room);
            await _roomRepository.SaveChangesAsync();
            await _activityLogService.LogCurrentUserAsync(ActivityActions.RoomCreated, EntityType, room.Id, $"Tạo phòng họp \"{room.Name}\"");

            return await GetAsync(room.Id, isAdmin: true);
        }

        // FR-ROOM-01
        public async Task<RoomDTO> UpdateAsync(int id, SaveRoomRequestDTO request)
        {
            var room = await _roomRepository.GetTrackedByIdAsync(id)
                ?? throw new AppException(ErrorCodes.NotFound);
            await EnsureNameAvailableAsync(request.Name, roomId: id);

            var currentIds = room.RoomEquipments.Select(re => re.EquipmentId).ToHashSet();
            var equipmentIds = await ValidateEquipmentAsync(request.EquipmentIds, currentIds);

            room.Name = request.Name;
            room.Location = request.Location;
            room.Capacity = request.Capacity;
            room.ImageFile = request.ImageFile;

            foreach (var removed in room.RoomEquipments.Where(re => !equipmentIds.Contains(re.EquipmentId)).ToList())
            {
                _roomRepository.RemoveEquipment(removed);
            }
            foreach (var addedId in equipmentIds.Where(equipmentId => !currentIds.Contains(equipmentId)))
            {
                room.RoomEquipments.Add(new RoomEquipment { RoomId = room.Id, EquipmentId = addedId });
            }
            await _roomRepository.SaveChangesAsync();
            await _activityLogService.LogCurrentUserAsync(ActivityActions.RoomUpdated, EntityType, id, $"Sửa phòng họp \"{room.Name}\"");

            return await GetAsync(id, isAdmin: true);
        }

        // FR-ROOM-02, BR-ROOM-02: chỉ ngừng hoạt động khi không còn cuộc họp Đã lên lịch trong tương lai
        public async Task<RoomDTO> SetActiveAsync(int id, bool isActive)
        {
            var room = await _roomRepository.GetTrackedByIdAsync(id)
                ?? throw new AppException(ErrorCodes.NotFound);

            if (room.IsActive != isActive)
            {
                if (!isActive && await _roomRepository.HasFutureScheduledMeetingsAsync(id, _timeProvider.GetUtcNow().UtcDateTime))
                {
                    throw new AppException(ErrorCodes.RoomHasFutureMeetings);
                }

                room.IsActive = isActive;
                await _roomRepository.SaveChangesAsync();
                if (!isActive)
                {
                    await _activityLogService.LogCurrentUserAsync(ActivityActions.RoomDeactivated, EntityType, id, $"Ngừng hoạt động phòng họp \"{room.Name}\"");
                }
            }

            return await GetAsync(id, isAdmin: true);
        }

        // FR-ROOM-02, BR-ROOM-02: xóa mềm, chỉ khi chưa từng có cuộc họp nào dùng phòng
        public async Task DeleteAsync(int id)
        {
            var room = await _roomRepository.GetTrackedByIdAsync(id)
                ?? throw new AppException(ErrorCodes.NotFound);

            if (await _roomRepository.HasAnyMeetingAsync(id))
            {
                throw new AppException(ErrorCodes.RoomInUse);
            }

            room.IsDeleted = true;
            await _roomRepository.SaveChangesAsync();
            await _activityLogService.LogCurrentUserAsync(ActivityActions.RoomDeleted, EntityType, id, $"Xóa phòng họp \"{room.Name}\"");
        }

        // BR-ROOM-01
        private async Task EnsureNameAvailableAsync(string name, int? roomId)
        {
            if (await _roomRepository.NameExistsAsync(name, roomId))
            {
                throw new AppException(ErrorCodes.RoomNameExists);
            }
        }

        // BR-ROOM-01, BR-ROOM-03: thiết bị phải tồn tại và đang dùng; thiết bị đã gán cho phòng từ trước vẫn được giữ dù đã ngừng dùng
        private async Task<HashSet<int>> ValidateEquipmentAsync(List<int> requestedIds, HashSet<int> alreadyAssignedIds)
        {
            var ids = requestedIds.ToHashSet();
            if (ids.Count == 0)
            {
                return ids;
            }

            var found = (await _roomRepository.GetEquipmentByIdsAsync(ids.ToList())).ToDictionary(e => e.Id);
            var missing = ids.Where(id => !found.ContainsKey(id)).ToList();
            if (missing.Count > 0)
            {
                throw new AppException(ErrorCodes.ValidationError, "Thiết bị không tồn tại");
            }

            var inactive = ids.Where(id => !found[id].IsActive && !alreadyAssignedIds.Contains(id)).ToList();
            if (inactive.Count > 0)
            {
                throw new AppException(ErrorCodes.ValidationError, "Thiết bị đã ngừng dùng, không gán thêm cho phòng được");
            }

            return ids;
        }

        private static RoomDTO ToDTO(Room room)
        {
            return new RoomDTO
            {
                Id = room.Id,
                Name = room.Name,
                Location = room.Location,
                Capacity = room.Capacity,
                IsActive = room.IsActive,
                ImageFile = room.ImageFile,
                Equipment = room.RoomEquipments
                    .Select(re => new EquipmentDTO { Id = re.Equipment.Id, Name = re.Equipment.Name, IsActive = re.Equipment.IsActive })
                    .OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList()
            };
        }
    }
}
