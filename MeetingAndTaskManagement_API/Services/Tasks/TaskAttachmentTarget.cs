using MeetingAndTaskManagement_API.Services.Attachments;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Services.Tasks
{
    // SRS 3B.3: tải tệp lên, xóa tệp của công việc (FR-TSK-13)
    public class TaskAttachmentTarget : IAttachmentTarget
    {
        private readonly ITaskService _taskService;

        public TaskAttachmentTarget(ITaskService taskService)
        {
            _taskService = taskService;
        }

        public AttachmentEntityType EntityType => AttachmentEntityType.Task;

        public async Task<AttachmentPermissions?> GetPermissionsAsync(int entityId, int userId, bool isAdmin)
        {
            var access = await _taskService.GetAttachmentAccessAsync(entityId, userId, isAdmin);
            return access == null ? null : new AttachmentPermissions(access.Value.CanUpload, access.Value.CanDeleteAny);
        }
    }
}
