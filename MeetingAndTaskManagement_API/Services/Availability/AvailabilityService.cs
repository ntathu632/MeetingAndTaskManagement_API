using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Repositories.Availability;
using MeetingAndTaskManagement_Contracts.DTO.Availability;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Availability
{
    public interface IAvailabilityService
    {
        // FR-MTG-17, BR-MTG-18
        Task<List<UserAvailabilityDTO>> GetAsync(AvailabilityQueryDTO query);
    }

    public class AvailabilityService : IAvailabilityService
    {
        private readonly IAvailabilityRepository _repository;

        public AvailabilityService(IAvailabilityRepository repository)
        {
            _repository = repository;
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
