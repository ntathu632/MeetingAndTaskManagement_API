using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Tasks;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Meetings
{
    public class TaskServiceLinkableTaskReader : ILinkableTaskReader
    {
        private readonly ITaskService _taskService;

        public TaskServiceLinkableTaskReader(ITaskService taskService)
        {
            _taskService = taskService;
        }

        public async Task<LinkableTask?> FindViewableAsync(int taskId, int userId, bool isAdmin)
        {
            try
            {
                var task = (await _taskService.GetAsync(taskId, userId, isAdmin)).Task;
                return new LinkableTask(task.Id, task.Title, task.Status, task.Priority, task.Assignee.Id, task.Assignee.FullName, task.DueDate, task.MeetingId);
            }
            catch (AppException exception) when (exception.Code == ErrorCodes.NotFound)
            {
                return null;
            }
        }
    }
}
