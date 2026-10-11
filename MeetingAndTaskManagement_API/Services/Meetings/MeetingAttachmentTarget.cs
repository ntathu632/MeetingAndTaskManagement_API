using MeetingAndTaskManagement_API.Repositories.Meetings;
using MeetingAndTaskManagement_API.Services.Attachments;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Services.Meetings
{
    // SRS 3B.1: tải tài liệu lên, xóa tài liệu của cuộc họp
    public class MeetingAttachmentTarget : IAttachmentTarget
    {
        private readonly IMeetingRepository _meetingRepository;

        public MeetingAttachmentTarget(IMeetingRepository meetingRepository)
        {
            _meetingRepository = meetingRepository;
        }

        public AttachmentEntityType EntityType => AttachmentEntityType.Meeting;

        public async Task<AttachmentPermissions?> GetPermissionsAsync(int entityId, int userId, bool isAdmin)
        {
            var meeting = await _meetingRepository.GetByIdAsync(entityId);
            if (meeting == null || !await MeetingService.CanViewAsync(_meetingRepository, meeting, userId, isAdmin))
            {
                return null;
            }

            var isHost = isAdmin || meeting.OrganizerId == userId || meeting.ChairId == userId;
            var isSecretary = meeting.SecretaryId == userId;
            var participant = meeting.Participants.FirstOrDefault(p => p.UserId == userId);
            // Người tham dự khác chỉ tải lên được khi chưa từ chối. Cuộc họp đã hủy chỉ đọc (phán đoán, SRS không nêu điều kiện trạng thái)
            var canUpload = meeting.Status != MeetingStatus.Cancelled
                && (isHost || isSecretary || participant is { Response: not ParticipantResponse.Declined });

            // Thư ký và người tham dự khác chỉ xóa được tệp do chính mình tải lên (xử lý ở AttachmentService)
            return new AttachmentPermissions(canUpload, isHost);
        }
    }
}
