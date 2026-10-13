using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Attachments;
using MeetingAndTaskManagement_Contracts.DTO.Auth;
using MeetingAndTaskManagement_Contracts.DTO.Labels;
using MeetingAndTaskManagement_Contracts.DTO.Projects;
using MeetingAndTaskManagement_Contracts.DTO.Tasks;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using MeetingAndTaskManagement_Web.ApiClients;
using MeetingAndTaskManagement_Web.Models;
using MeetingAndTaskManagement_Web.Models.Attachments;
using MeetingAndTaskManagement_Web.Models.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.WebUtilities;

namespace MeetingAndTaskManagement_Web.Controllers
{
    // SCR-15, 17, 18: danh sách, tạo / sửa, chi tiết công việc (FR-TSK-01 → 04, 08, 09, 16)
    public class TasksController : Controller
    {
        private const int PageSize = 20;
        private const int HistoryPageSize = 10;
        private const int CommentPageSize = 10;
        // API tối đa 100 bản ghi một trang; đủ cho các ô chọn của nhóm nhỏ
        private const int OptionCount = 100;

        // Mã lỗi nghiệp vụ -> trường trên form
        private static readonly Dictionary<string, string> FormFieldByCode = new()
        {
            [ErrorCodes.AssigneeOutOfScope] = nameof(TaskFormViewModel.AssigneeId),
            [ErrorCodes.UserInactive] = nameof(TaskFormViewModel.AssigneeId)
        };

        private readonly ApiClient _apiClient;

        public TasksController(ApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        // Danh sách công việc của tôi (luôn phạm vi "Mine"). Tab "Hoàn thành" chọn bằng cờ Completed, nên trạng thái Done trong query được đổi thành cờ đó
        public async Task<IActionResult> Index([FromQuery] TaskFilterViewModel filter)
        {
            filter.Scope = TaskListScope.Mine;
            filter.ProjectId = null;
            filter.Completed = filter.Completed || filter.Status == WorkTaskStatus.Done;
            filter.Status = null;
            var query = new Dictionary<string, string?>
            {
                ["scope"] = filter.Scope.ToString(),
                ["projectId"] = filter.ProjectId?.ToString(),
                ["keyword"] = filter.Keyword,
                ["completed"] = filter.Completed ? "true" : "false",
                ["priority"] = filter.Priority?.ToString(),
                ["overdue"] = filter.Overdue ? "true" : null,
                ["page"] = Math.Max(filter.Page, 1).ToString(),
                ["pageSize"] = PageSize.ToString()
            };
            var url = QueryHelpers.AddQueryString("tasks",
                query.Where(p => !string.IsNullOrWhiteSpace(p.Value)).ToDictionary(p => p.Key, p => p.Value));
            var result = await _apiClient.GetAsync<PagedResultDTO<TaskListItemDTO>>(url);

            return View(new TaskListViewModel
            {
                Filter = filter,
                Tasks = result.Items,
                Pagination = new PaginationViewModel(result.Page, result.TotalPages, result.TotalItems, page =>
                    Url.Action(nameof(Index), new { filter.Scope, filter.ProjectId, filter.Keyword, filter.Status, filter.Priority, filter.Overdue, filter.Completed, page })!)
            });
        }

        // Chi tiết công việc; ETag lấy ở đây để các nút thao tác gửi lại làm If-Match
        public async Task<IActionResult> Details(int id, int historyPage = 1, int? commentPage = null)
        {
            var result = await GetTaskOrNullAsync(id);
            if (result == null)
            {
                return NotFound();
            }

            return View(new TaskDetailsViewModel { Task = result.Value, ETag = result.ETag ?? string.Empty });
        }

        // Đánh dấu xong hoặc mở lại. Bấm từ danh sách thì quay về danh sách, sang tab ngược lại để việc vừa đổi biến khỏi tab đang xem
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetCompletion(int id, bool completed, string? eTag, bool fromList = false)
        {
            if (string.IsNullOrWhiteSpace(eTag)) return RedirectToAction(nameof(Details), new { id });
            var result = await GetTaskOrNullAsync(id);
            if (result == null) return NotFound();
            var response = await RunAsync(id,
                () => _apiClient.PatchAsync<TaskDTO>($"tasks/{id}/completion", new SetTaskCompletionRequestDTO { Completed = completed }, eTag),
                completed ? "Đã đánh dấu xong" : "Đã mở lại công việc");
            return fromList && response is RedirectToActionResult ? RedirectToAction(nameof(Index), new { completed = !completed }) : response;
        }

        // Mở form tạo việc; mặc định giao cho chính người tạo, gắn sẵn dự án nếu mở từ trang dự án
        [HttpGet]
        public async Task<IActionResult> Create(int? projectId)
        {
            var currentUser = await _apiClient.GetAsync<CurrentUserDTO>("auth/me");
            var model = new TaskFormViewModel { ProjectId = projectId, AssigneeId = currentUser.Id };
            await FillOptionsAsync(model);
            return View(model);
        }

        // Lưu công việc mới; lỗi từ API gắn vào ô tương ứng của form
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(TaskFormViewModel model)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    var task = await _apiClient.PostAsync<TaskDTO>("tasks", ToRequest(model));
                    TempData[AccountController.SuccessMessageKey] = "Đã tạo công việc";
                    return RedirectToAction(nameof(Details), new { id = task.Id });
                }
                catch (ApiException exception) when (TryAddFormError(exception))
                {
                    // Lỗi đã nằm trong ModelState, hiển thị lại form
                }
            }

            await FillOptionsAsync(model);
            return View(model);
        }

        // Mở form sửa; người không có quyền sửa quay về trang chi tiết kèm thông báo
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var result = await GetTaskOrNullAsync(id);
            if (result == null)
            {
                return NotFound();
            }

            var task = result.Value;
            if (!task.CanEdit)
            {
                TempData[AccountController.ErrorMessageKey] = "Bạn không sửa được công việc này";
                return RedirectToAction(nameof(Details), new { id });
            }

            var model = new TaskFormViewModel
            {
                Id = task.Id,
                ETag = result.ETag,
                Title = task.Title,
                Description = task.Description,
                ProjectId = task.ProjectId,
                AssigneeId = task.Assignee.Id,
                StartDate = task.StartDate,
                DueDate = task.DueDate,
                Priority = task.Priority,
                RequireApproval = task.RequireApproval
            };
            await FillOptionsAsync(model);
            return View(model);
        }

        // Lưu chỉnh sửa kèm ETag (If-Match); thiếu ETag thì mở lại form để lấy bản mới
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, TaskFormViewModel model)
        {
            model.Id = id;
            if (string.IsNullOrEmpty(model.ETag))
            {
                return RedirectToAction(nameof(Edit), new { id });
            }

            if (ModelState.IsValid)
            {
                try
                {
                    await _apiClient.PutAsync<TaskDTO>($"tasks/{id}", ToRequest(model), model.ETag);
                    TempData[AccountController.SuccessMessageKey] = "Đã cập nhật công việc";
                    return RedirectToAction(nameof(Details), new { id });
                }
                catch (ApiException exception) when (exception.Code == ErrorCodes.ConcurrencyConflict)
                {
                    // SRS 9.1: tải lại dữ liệu mới nhất và báo
                    TempData[AccountController.ErrorMessageKey] = "Công việc vừa được người khác cập nhật, vui lòng kiểm tra lại rồi lưu";
                    return RedirectToAction(nameof(Edit), new { id });
                }
                catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound && exception.Code == ErrorCodes.NotFound && !IsProjectChosen(model))
                {
                    return NotFound();
                }
                catch (ApiException exception) when (exception.Code is ErrorCodes.TaskClosed or ErrorCodes.ProjectArchived)
                {
                    TempData[AccountController.ErrorMessageKey] = exception.Problem.Detail ?? exception.Problem.Title;
                    return RedirectToAction(nameof(Details), new { id });
                }
                catch (ApiException exception) when (TryAddFormError(exception))
                {
                    // Lỗi đã nằm trong ModelState, hiển thị lại form
                }
            }

            await FillOptionsAsync(model);
            return View(model);
        }

        // FR-TSK-04
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> ChangeStatus(int id, WorkTaskStatus? status, string? reason, string? eTag)
        {
            if (status == null || string.IsNullOrEmpty(eTag))
            {
                return Task.FromResult<IActionResult>(RedirectToAction(nameof(Details), new { id }));
            }

            return RunAsync(id,
                () => _apiClient.PatchAsync<TaskDTO>($"tasks/{id}/status", new ChangeTaskStatusRequestDTO { Status = status, Reason = reason }, eTag),
                "Đã đổi trạng thái công việc");
        }

        // SCR-16 (FR-TSK-07): không chọn dự án là bảng "việc của tôi"
        public async Task<IActionResult> Board(int? projectId)
        {
            await Task.CompletedTask;
            return RedirectToAction(nameof(Index));
        }

        // SRS 9.3: kéo thẻ sang cột khác (FR-TSK-04, 07)
        [HttpPost("/ajax/tasks/{id:int}/status")]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> AjaxChangeStatus(int id, [FromBody] TaskStatusAjaxRequest request)
        {
            if (!Enum.TryParse<WorkTaskStatus>(request.Status, out var status) || !Enum.IsDefined(status) || string.IsNullOrEmpty(request.ETag))
            {
                return Task.FromResult<IActionResult>(BadRequest(new { message = "Thiếu trạng thái hoặc phiên bản dữ liệu" }));
            }

            return RunAjaxAsync(() => _apiClient.PatchWithETagAsync<TaskDTO>(
                $"tasks/{id}/status", new ChangeTaskStatusRequestDTO { Status = status, Reason = request.Reason }, request.ETag));
        }

        // SRS 9.3: đổi thứ tự thẻ trong cột (FR-TSK-17)
        [HttpPost("/ajax/tasks/{id:int}/position")]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> AjaxMove(int id, [FromBody] TaskPositionAjaxRequest request)
        {
            return RunAjaxAsync(() => _apiClient.PatchWithETagAsync<TaskDTO>(
                $"tasks/{id}/position", new MoveTaskRequestDTO { AfterTaskId = request.AfterTaskId }, null));
        }

        // Thành công: trạng thái mới của thẻ. Lỗi nghiệp vụ và 404: mã HTTP của API kèm thông báo để thẻ quay về cột cũ
        private async Task<IActionResult> RunAjaxAsync(Func<Task<ApiResult<TaskDTO>>> action)
        {
            try
            {
                var result = await action();
                var task = result.Value;
                return Json(new
                {
                    eTag = result.ETag,
                    status = task.Status.ToString(),
                    allowedTransitions = task.AllowedTransitions.Select(s => s.ToString()),
                    progress = task.Progress,
                    canReview = task.CanReview,
                    isOverdue = task.IsOverdue
                });
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return NotFound(new { message = "Không tìm thấy công việc" });
            }
            catch (ApiException exception) when (IsBusinessError(exception))
            {
                return StatusCode(exception.Status, new { message = DescribeError(exception) });
            }
        }

        // FR-TSK-06
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> UpdateProgress(int id, int? progress, string? eTag)
        {
            if (progress == null || string.IsNullOrEmpty(eTag))
            {
                return Task.FromResult<IActionResult>(RedirectToAction(nameof(Details), new { id }));
            }

            return RunAsync(id,
                () => _apiClient.PatchAsync<TaskDTO>($"tasks/{id}/progress", new UpdateTaskProgressRequestDTO { Progress = progress }, eTag),
                "Đã cập nhật tiến độ");
        }

        // FR-TSK-11
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> AddComment(int id, string? content, List<int>? mentionedUserIds)
        {
            return RunAsync(id,
                () => _apiClient.PostAsync<TaskCommentDTO>($"tasks/{id}/comments",
                    new SaveTaskCommentRequestDTO { Content = content ?? string.Empty, MentionedUserIds = mentionedUserIds ?? new List<int>() }),
                "Đã đăng bình luận");
        }

        // FR-TSK-11: sửa nội dung bình luận của chính mình; giữ nguyên người được nhắc tên
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> EditComment(int id, int commentId, string? content, List<int>? mentionedUserIds)
        {
            return RunAsync(id,
                () => _apiClient.PutAsync<TaskCommentDTO>($"tasks/{id}/comments/{commentId}",
                    new SaveTaskCommentRequestDTO { Content = content ?? string.Empty, MentionedUserIds = mentionedUserIds ?? new List<int>() }),
                "Đã sửa bình luận");
        }

        // FR-TSK-11
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> DeleteComment(int id, int commentId)
        {
            return RunAsync(id, () => _apiClient.DeleteAsync($"tasks/{id}/comments/{commentId}"), "Đã xóa bình luận");
        }

        // FR-TSK-15: thay toàn bộ nhãn của công việc theo các ô được chọn
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> SetLabels(int id, List<int>? labelIds)
        {
            return RunAsync(id,
                () => _apiClient.PutAsync<List<LabelDTO>>($"tasks/{id}/labels", new SetTaskLabelsRequestDTO { LabelIds = labelIds ?? new List<int>() }),
                "Đã cập nhật nhãn");
        }

        // FR-TSK-12: userId bỏ trống là tự theo dõi
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> AddWatcher(int id, int? userId)
        {
            var watcherId = userId ?? (HttpContext.Items[CurrentUserFilter.ItemKey] as CurrentUserDTO)?.Id;
            if (watcherId == null)
            {
                return Task.FromResult<IActionResult>(RedirectToAction(nameof(Details), new { id }));
            }

            return RunAsync(id,
                () => _apiClient.PostAsync<TaskWatcherDTO>($"tasks/{id}/watchers", new AddTaskWatcherRequestDTO { UserId = watcherId }),
                userId == null ? "Bạn đang theo dõi công việc này" : "Đã thêm người theo dõi");
        }

        // FR-TSK-12: userId bỏ trống là bỏ theo dõi chính mình
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> RemoveWatcher(int id, int? userId)
        {
            var watcherId = userId ?? (HttpContext.Items[CurrentUserFilter.ItemKey] as CurrentUserDTO)?.Id;
            if (watcherId == null)
            {
                return Task.FromResult<IActionResult>(RedirectToAction(nameof(Details), new { id }));
            }

            return RunAsync(id,
                () => _apiClient.DeleteAsync($"tasks/{id}/watchers/{watcherId}"),
                userId == null ? "Bạn đã bỏ theo dõi công việc này" : "Đã xóa người theo dõi");
        }

        // FR-TSK-10
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> AddChecklistItem(int id, string? content)
        {
            return RunAsync(id,
                () => _apiClient.PostAsync<ChecklistItemDTO>($"tasks/{id}/checklist", new AddChecklistItemRequestDTO { Content = content ?? string.Empty }),
                "Đã thêm mục checklist");
        }

        // FR-TSK-10: sửa nội dung hoặc đánh dấu xong / chưa xong
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> SaveChecklistItem(int id, int itemId, string? content, bool isDone)
        {
            return RunAsync(id,
                () => _apiClient.PutAsync<ChecklistItemDTO>($"tasks/{id}/checklist/{itemId}",
                    new UpdateChecklistItemRequestDTO { Content = content ?? string.Empty, IsDone = isDone }),
                "Đã cập nhật checklist");
        }

        // FR-TSK-10: đưa mục lên hoặc xuống một bậc; thứ tự mới nằm giữa hai mục kề bên ở vị trí mới
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> MoveChecklistItem(int id, int itemId, bool up)
        {
            return RunAsync(id, async () =>
            {
                var items = await _apiClient.GetAsync<List<ChecklistItemDTO>>($"tasks/{id}/checklist");
                var index = items.FindIndex(i => i.Id == itemId);
                var target = up ? index - 1 : index + 1;
                if (index < 0 || target < 0 || target >= items.Count)
                {
                    return;
                }

                var beyond = up ? target - 1 : target + 1;
                var sortOrder = beyond < 0 || beyond >= items.Count
                    ? items[target].SortOrder + (up ? -1 : 1)
                    : (items[target].SortOrder + items[beyond].SortOrder) / 2;
                var item = items[index];
                await _apiClient.PutAsync<ChecklistItemDTO>($"tasks/{id}/checklist/{itemId}",
                    new UpdateChecklistItemRequestDTO { Content = item.Content, IsDone = item.IsDone, SortOrder = sortOrder });
            }, "Đã đổi thứ tự checklist");
        }

        // FR-TSK-10
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> DeleteChecklistItem(int id, int itemId)
        {
            return RunAsync(id, () => _apiClient.DeleteAsync($"tasks/{id}/checklist/{itemId}"), "Đã xóa mục checklist");
        }

        // FR-TSK-05
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Review(int id, bool? approved, string? note, string? eTag)
        {
            if (approved == null || string.IsNullOrEmpty(eTag))
            {
                return Task.FromResult<IActionResult>(RedirectToAction(nameof(Details), new { id }));
            }

            return RunAsync(id,
                () => _apiClient.PostAsync<TaskDTO>($"tasks/{id}/review", new ReviewTaskRequestDTO { Approved = approved, Note = note }, eTag),
                approved.Value ? "Đã chấp nhận công việc" : "Đã trả lại công việc");
        }

        // Trang xác nhận: không dùng hộp thoại của trình duyệt để dùng được tốt trên điện thoại
        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var result = await GetTaskOrNullAsync(id);
            if (result == null)
            {
                return NotFound();
            }
            if (!result.Value.CanDelete)
            {
                TempData[AccountController.ErrorMessageKey] = "Chỉ người giao xóa được công việc, và chỉ khi công việc ở trạng thái Cần làm hoặc Đã hủy";
                return RedirectToAction(nameof(Details), new { id });
            }

            return View(new TaskDeleteConfirmViewModel { TaskId = id, Title = result.Value.Title, ETag = result.ETag ?? string.Empty });
        }

        // Xóa công việc sau khi đã xác nhận; bắt buộc có ETag
        [HttpPost]
        [ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id, string? eTag)
        {
            if (string.IsNullOrEmpty(eTag))
            {
                return RedirectToAction(nameof(Details), new { id });
            }

            try
            {
                await _apiClient.DeleteAsync($"tasks/{id}", eTag);
                TempData[AccountController.SuccessMessageKey] = "Đã xóa công việc";
                return RedirectToAction(nameof(Index));
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return NotFound();
            }
            catch (ApiException exception) when (IsBusinessError(exception))
            {
                TempData[AccountController.ErrorMessageKey] = DescribeError(exception);
                return RedirectToAction(nameof(Details), new { id });
            }
        }

        // Thao tác ghi: thành công thì báo; lỗi nghiệp vụ (409, 412, 403 FORBIDDEN...) thì báo ngay trên trang chi tiết
        private async Task<IActionResult> RunAsync(int id, Func<Task> action, string successMessage)
        {
            try
            {
                await action();
                TempData[AccountController.SuccessMessageKey] = successMessage;
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return NotFound();
            }
            catch (ApiException exception) when (IsBusinessError(exception))
            {
                TempData[AccountController.ErrorMessageKey] = DescribeError(exception);
            }
            return RedirectToAction(nameof(Details), new { id });
        }

        // Đổi lỗi API thành câu cho người dùng: xung đột phiên bản có câu riêng, còn lại lấy lỗi đầu tiên hoặc Detail
        private static string DescribeError(ApiException exception)
        {
            var firstError = exception.Problem.Errors.SelectMany(e => e.Value).FirstOrDefault();
            return exception.Code == ErrorCodes.ConcurrencyConflict
                ? "Công việc vừa được người khác cập nhật, vui lòng kiểm tra lại rồi thao tác"
                : firstError ?? exception.Problem.Detail ?? exception.Problem.Title;
        }

        // 400, 409, 412, 403 FORBIDDEN và 403 ASSIGNEE_OUT_OF_SCOPE là lỗi nghiệp vụ; PASSWORD_CHANGE_REQUIRED và 401 để bộ lọc chung xử lý
        private static bool IsBusinessError(ApiException exception)
        {
            return exception.Status is StatusCodes.Status400BadRequest or StatusCodes.Status409Conflict or StatusCodes.Status412PreconditionFailed
                || exception.Code is ErrorCodes.Forbidden or ErrorCodes.AssigneeOutOfScope;
        }

        // Dự án không xem được cũng trả 404; trên form tạo/sửa thì báo tại ô dự án thay vì trang "Không tìm thấy"
        private bool TryAddFormError(ApiException exception)
        {
            if (exception.Status == StatusCodes.Status404NotFound)
            {
                ModelState.AddModelError(nameof(TaskFormViewModel.ProjectId), "Dự án không tồn tại hoặc bạn không phải thành viên dự án");
                return true;
            }

            return ModelState.TryAddApiProblem(exception, FormFieldByCode);
        }

        // Form có chọn dự án không. Khi lưu sửa mà API trả 404 và không chọn dự án thì 404 đó là của chính công việc; có chọn dự án thì có thể là dự án không còn nên xử lý khác
        private static bool IsProjectChosen(TaskFormViewModel model) => model.ProjectId != null;

        // 404 (không tồn tại hoặc không xem được) trả null; 403 và các lỗi khác để bộ lọc chung xử lý
        private async Task<ApiResult<TaskDTO>?> GetTaskOrNullAsync(int id)
        {
            try
            {
                return await _apiClient.GetWithETagAsync<TaskDTO>($"tasks/{id}");
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return null;
            }
        }

        // FR-TSK-13: tệp đính kèm hiển thị bằng partial dùng chung _AttachmentList; lỗi tải danh sách không làm hỏng cả trang
        private async Task<AttachmentListViewModel?> LoadAttachmentsAsync(int taskId)
        {
            try
            {
                var list = await _apiClient.GetAsync<AttachmentListDTO>($"attachments?entityType={AttachmentEntityType.Task}&entityId={taskId}");
                return new AttachmentListViewModel
                {
                    EntityType = AttachmentEntityType.Task,
                    EntityId = taskId,
                    List = list,
                    ReturnUrl = Url.Action(nameof(Details), new { id = taskId }) ?? "/"
                };
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return null;
            }
        }

        // Danh sách dự án cho ô chọn
        private async Task<List<SelectListItem>> GetProjectOptionsAsync()
        {
            var projects = await _apiClient.GetAsync<PagedResultDTO<ProjectListItemDTO>>($"projects?pageSize={OptionCount}");
            return projects.Items.Select(p => new SelectListItem(p.Name, p.Id.ToString())).ToList();
        }

        // Dự án chưa lưu trữ của người dùng, và người dùng đang hoạt động; API vẫn kiểm tra phạm vi giao việc (BR-TSK-01)
        private async Task FillOptionsAsync(TaskFormViewModel model)
        {
            model.ProjectOptions = await GetProjectOptionsAsync();
            var users = await _apiClient.GetAsync<PagedResultDTO<UserDTO>>($"users?pageSize={OptionCount}&isActive=true&sortBy=fullName");
            // Trùng họ tên thì kèm email (duy nhất) để phân biệt
            var duplicatedNames = users.Items.GroupBy(u => u.FullName.Trim(), StringComparer.CurrentCultureIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
            model.AssigneeOptions = users.Items.Select(u => new SelectListItem(duplicatedNames.Contains(u.FullName.Trim()) ? $"{u.FullName} ({u.Email})" : u.FullName, u.Id.ToString())).ToList();
        }

        // Đổi dữ liệu form sang yêu cầu gửi API
        private static SaveTaskRequestDTO ToRequest(TaskFormViewModel model)
        {
            return new SaveTaskRequestDTO
            {
                Title = model.Title,
                Description = model.Description,
                ProjectId = model.ProjectId,
                AssigneeId = model.AssigneeId,
                StartDate = model.StartDate,
                DueDate = model.DueDate,
                Priority = model.Priority,
                RequireApproval = model.RequireApproval
            };
        }
    }
}
