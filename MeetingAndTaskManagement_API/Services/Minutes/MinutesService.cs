using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Meetings;
using MeetingAndTaskManagement_API.Repositories.Minutes;
using MeetingAndTaskManagement_API.Services.Meetings;
using MeetingAndTaskManagement_Contracts.DTO.Minutes;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Minutes
{
    public class MinutesService : IMinutesService
    {
        private readonly IMeetingRepository _meetingRepository;
        private readonly IMinutesRepository _minutesRepository;
        private readonly IMinutesHtmlSanitizer _sanitizer;

        public MinutesService(IMeetingRepository meetingRepository, IMinutesRepository minutesRepository, IMinutesHtmlSanitizer sanitizer)
        {
            _meetingRepository = meetingRepository;
            _minutesRepository = minutesRepository;
            _sanitizer = sanitizer;
        }

        public async Task<MinutesResult> GetAsync(int meetingId, int userId, bool isAdmin)
        {
            var meeting = await LoadViewableAsync(meetingId, userId, isAdmin);
            var minutes = await _minutesRepository.GetByMeetingIdAsync(meetingId);
            return ToResult(meeting, minutes, userId);
        }

        public async Task<MinutesResult> SaveAsync(int meetingId, int userId, bool isAdmin, byte[]? expectedRowVersion, SaveMinutesRequestDTO request)
        {
            var meeting = await LoadViewableAsync(meetingId, userId, isAdmin);
            // 3B.1: chỉ chủ trì và thư ký soạn biên bản (người tổ chức và Admin không kiêm hai vai trò này thì không)
            if (!IsMinuteTaker(meeting, userId))
            {
                throw new AppException(ErrorCodes.Forbidden);
            }
            // BR-MIN-01, BR-MIN-02: chỉ khi Đang họp; Đã kết thúc là chỉ đọc
            if (meeting.Status != MeetingStatus.InProgress)
            {
                throw new AppException(ErrorCodes.MeetingNotEditable);
            }

            var content = string.IsNullOrWhiteSpace(request.Content) ? null : _sanitizer.Sanitize(request.Content);
            if (content is { Length: > SaveMinutesRequestDTO.MaxContentLength })
            {
                throw new AppException(ErrorCodes.ValidationError, "Nội dung biên bản tối đa 200.000 ký tự");
            }
            var conclusion = string.IsNullOrWhiteSpace(request.Conclusion) ? null : request.Conclusion.Trim();
            if (conclusion is { Length: > SaveMinutesRequestDTO.MaxConclusionLength })
            {
                throw new AppException(ErrorCodes.ValidationError, "Kết luận tối đa 4.000 ký tự");
            }
            if (content == string.Empty)
            {
                content = null;
            }

            var minutes = await _minutesRepository.GetByMeetingIdAsync(meetingId);
            if (minutes == null)
            {
                // Lần lưu đầu: bắt buộc If-None-Match: * (thiếu → 428, đã có người lưu trước → 412)
                if (expectedRowVersion != null)
                {
                    throw new AppException(ErrorCodes.ConcurrencyConflict);
                }
                minutes = new MeetingMinutes { MeetingId = meetingId, Content = content, Conclusion = conclusion, CreatedBy = userId };
                _minutesRepository.Add(minutes);
            }
            else
            {
                if (expectedRowVersion == null)
                {
                    throw new AppException(ErrorCodes.ConcurrencyConflict);
                }
                if (!minutes.RowVersion.SequenceEqual(expectedRowVersion))
                {
                    throw new AppException(ErrorCodes.ConcurrencyConflict);
                }
                minutes.Content = content;
                minutes.Conclusion = conclusion;
            }

            try
            {
                await _minutesRepository.SaveChangesAsync();
            }
            catch (ConcurrencyConflictException)
            {
                throw new AppException(ErrorCodes.ConcurrencyConflict);
            }

            return ToResult(meeting, minutes, userId);
        }

        // 404 khi không có hoặc không xem được cuộc họp
        private async Task<Meeting> LoadViewableAsync(int meetingId, int userId, bool isAdmin)
        {
            var meeting = await _meetingRepository.GetByIdAsync(meetingId);
            if (meeting == null || !await MeetingService.CanViewAsync(_meetingRepository, meeting, userId, isAdmin))
            {
                throw new AppException(ErrorCodes.NotFound);
            }
            return meeting;
        }

        private static bool IsMinuteTaker(Meeting meeting, int userId) => meeting.ChairId == userId || meeting.SecretaryId == userId;

        private static MinutesResult ToResult(Meeting meeting, MeetingMinutes? minutes, int userId)
        {
            var dto = new MinutesDTO
            {
                MeetingId = meeting.Id,
                Content = minutes?.Content,
                Conclusion = minutes?.Conclusion,
                UpdatedAt = minutes?.UpdatedAt ?? minutes?.CreatedAt,
                CanEdit = meeting.Status == MeetingStatus.InProgress && IsMinuteTaker(meeting, userId)
            };
            // Biên bản mới tạo chưa có RowVersion khi chưa lưu vào CSDL; sau SaveChanges EF đã điền
            var eTag = minutes == null || minutes.RowVersion.Length == 0 ? null : $"\"{Convert.ToBase64String(minutes.RowVersion)}\"";
            return new MinutesResult(dto, eTag);
        }
    }
}
