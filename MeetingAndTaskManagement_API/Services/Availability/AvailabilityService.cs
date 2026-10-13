using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Repositories.Availability;
using MeetingAndTaskManagement_API.Repositories.Meetings;
using MeetingAndTaskManagement_Contracts.DTO.Availability;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Availability
{
    public interface IAvailabilityService
    {
        // FR-MTG-17, BR-MTG-18
        Task<List<UserAvailabilityDTO>> GetAsync(AvailabilityQueryDTO query);

        // BR-MTG-04a: những người đang bận (có cuộc họp khác giao khung giờ) trong số người được hỏi
        Task<List<UserConflictDTO>> GetConflictsAsync(ConflictQueryDTO query);
    }

    public class AvailabilityService : IAvailabilityService
    {
        private readonly IAvailabilityRepository _repository;
        private readonly IMeetingRepository _meetingRepository;

        public AvailabilityService(IAvailabilityRepository repository, IMeetingRepository meetingRepository)
        {
            _repository = repository;
            _meetingRepository = meetingRepository;
        }

        public async Task<List<UserConflictDTO>> GetConflictsAsync(ConflictQueryDTO query)
        {
            var userIds = new List<int>();
            foreach (var token in (query.UserIds ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!int.TryParse(token, out var id) || id < 1)
                {
                    throw new AppException(ErrorCodes.ValidationError, "Danh sách người dùng không hợp lệ");
                }
                if (!userIds.Contains(id))
                {
                    userIds.Add(id);
                }
            }
            if (userIds.Count == 0)
            {
                return new List<UserConflictDTO>();
            }
            if (userIds.Count > ConflictQueryDTO.MaxUsers)
            {
                throw new AppException(ErrorCodes.ValidationError, $"Chỉ kiểm tra được tối đa {ConflictQueryDTO.MaxUsers} người một lần");
            }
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
            if ((end - start).TotalHours > ConflictQueryDTO.MaxHours)
            {
                throw new AppException(ErrorCodes.ValidationError, $"Khung giờ tối đa {ConflictQueryDTO.MaxHours} giờ");
            }

            var busy = await _meetingRepository.FindBusyParticipantsAsync(userIds, start, end, query.ExcludeMeetingId);
            return busy.Select(b => new UserConflictDTO { UserId = b.UserId, ConflictStart = b.ConflictStart, ConflictEnd = b.ConflictEnd }).ToList();
        }

        public async Task<List<UserAvailabilityDTO>> GetAsync(AvailabilityQueryDTO query)
        {
            var userIds = new List<int>();
            foreach (var token in (query.UserIds ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!int.TryParse(token, out var id) || id < 1)
                {
                    throw new AppException(ErrorCodes.ValidationError, "Danh sách người dùng không hợp lệ");
                }
                if (!userIds.Contains(id))
                {
                    userIds.Add(id);
                }
            }
            if (userIds.Count == 0)
            {
                throw new AppException(ErrorCodes.ValidationError, "Vui lòng chọn ít nhất một người");
            }
            if (userIds.Count > AvailabilityQueryDTO.MaxUsers)
            {
                throw new AppException(ErrorCodes.ValidationError, $"Chỉ xem được tối đa {AvailabilityQueryDTO.MaxUsers} người một lần");
            }
            if (query.From == null || query.To == null)
            {
                throw new AppException(ErrorCodes.ValidationError, "Vui lòng chọn khoảng thời gian cần xem");
            }
            var from = query.From.Value.UtcDateTime;
            var to = query.To.Value.UtcDateTime;
            if (to <= from)
            {
                throw new AppException(ErrorCodes.ValidationError, "Thời gian kết thúc phải sau thời gian bắt đầu");
            }
            if ((to - from).TotalDays > AvailabilityQueryDTO.MaxDays)
            {
                throw new AppException(ErrorCodes.ValidationError, $"Chỉ xem được tối đa {AvailabilityQueryDTO.MaxDays} ngày một lần");
            }

            var rows = (await _repository.GetRowsAsync(userIds, from, to)).ToLookup(r => r.UserId);
            return userIds.Select(id => new UserAvailabilityDTO
            {
                UserId = id,
                Slots = rows[id].Select(r => new AvailabilitySlotDTO
                {
                    Start = r.Start,
                    End = r.End,
                    Status = r.Response == ParticipantResponse.Tentative ? AvailabilityStatus.Tentative : AvailabilityStatus.Busy
                }).ToList()
            }).ToList();
        }
    }
}
