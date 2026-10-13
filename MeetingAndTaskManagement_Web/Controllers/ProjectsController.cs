using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Projects;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using MeetingAndTaskManagement_Web.ApiClients;
using MeetingAndTaskManagement_Web.Models;
using MeetingAndTaskManagement_Web.Models.Projects;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace MeetingAndTaskManagement_Web.Controllers
{
    // SCR-12, 13, 14: danh sách, tạo / sửa, chi tiết và thành viên dự án (FR-PRJ-01 → 05, 07)
    public class ProjectsController : Controller
    {
        private const int PageSize = 20;
        private const int CandidateCount = 10;

        private readonly ApiClient _apiClient;

        public ProjectsController(ApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        // Danh sách dự án: lọc theo từ khóa, trạng thái, xem dự án đã lưu trữ; phân trang
        public async Task<IActionResult> Index([FromQuery] ProjectFilterViewModel filter)
        {
            var query = new Dictionary<string, string?>
            {
                ["keyword"] = filter.Keyword,
                ["status"] = filter.Status?.ToString(),
                ["archived"] = filter.Archived ? "true" : null,
                ["page"] = Math.Max(filter.Page, 1).ToString(),
                ["pageSize"] = PageSize.ToString()
            };
            var url = QueryHelpers.AddQueryString("projects",
                query.Where(p => !string.IsNullOrWhiteSpace(p.Value)).ToDictionary(p => p.Key, p => p.Value));
            var result = await _apiClient.GetAsync<PagedResultDTO<ProjectListItemDTO>>(url);

            return View(new ProjectListViewModel
            {
                Filter = filter,
                Projects = result.Items,
                CanCreate = User.IsInRole("Manager") || User.IsInRole("Admin"),
                Pagination = new PaginationViewModel(result.Page, result.TotalPages, result.TotalItems, page =>
                    Url.Action(nameof(Index), new { filter.Keyword, filter.Status, filter.Archived, page })!)
            });
        }

        // Chi tiết dự án kèm tiến độ; ETag lấy ở đây để các nút lưu trữ/bỏ lưu trữ gửi lại làm If-Match
        public async Task<IActionResult> Details(int id)
        {
            var result = await GetProjectOrNullAsync(id);
            if (result == null)
            {
                return NotFound();
            }

            var progress = await _apiClient.GetAsync<ProjectProgressDTO>($"projects/{id}/progress");
            return View(new ProjectDetailsViewModel { Project = result.Value, Progress = progress, ETag = result.ETag ?? string.Empty });
        }

        // FR-PRJ-01: chỉ Manager và Admin; API vẫn kiểm tra lại
        [HttpGet]
        public IActionResult Create()
        {
            if (!User.IsInRole("Manager") && !User.IsInRole("Admin"))
            {
                return StatusCode(StatusCodes.Status403Forbidden);
            }

            return View(new ProjectFormViewModel());
        }

        // Tạo dự án; lỗi từ API được gắn vào ô tương ứng của form
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ProjectFormViewModel model)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    var project = await _apiClient.PostAsync<ProjectDTO>("projects", ToRequest(model));
                    TempData[AccountController.SuccessMessageKey] = "Đã tạo dự án";
                    return RedirectToAction(nameof(Details), new { id = project.Id });
                }
                catch (ApiException exception) when (ModelState.TryAddApiProblem(exception))
                {
                    // Lỗi đã nằm trong ModelState, hiển thị lại form
                }
            }

            return View(model);
        }

        // Mở form sửa dự án. Chỉ người quản lý dự án sửa được, dự án đã lưu trữ thì không sửa
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var result = await GetProjectOrNullAsync(id);
            if (result == null)
            {
                return NotFound();
            }

            var project = result.Value;
            if (!project.CanManage)
            {
                return StatusCode(StatusCodes.Status403Forbidden);
            }
            if (project.IsArchived)
            {
                TempData[AccountController.ErrorMessageKey] = "Dự án đã lưu trữ, bỏ lưu trữ trước khi sửa";
                return RedirectToAction(nameof(Details), new { id });
            }

            return View(new ProjectFormViewModel
            {
                Id = project.Id,
                ETag = result.ETag,
                Name = project.Name,
                Description = project.Description,
                StartDate = project.StartDate,
                EndDate = project.EndDate
            });
        }

        // Lưu chỉnh sửa; thiếu ETag (form mở từ trang cũ) thì quay lại mở form lại để lấy ETag mới
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, ProjectFormViewModel model)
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
                    await _apiClient.PutAsync<ProjectDTO>($"projects/{id}", ToRequest(model), model.ETag);
                    TempData[AccountController.SuccessMessageKey] = "Đã cập nhật dự án";
                    return RedirectToAction(nameof(Details), new { id });
                }
                catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
                {
                    return NotFound();
                }
                catch (ApiException exception) when (exception.Code == ErrorCodes.ConcurrencyConflict)
                {
                    // SRS 9.1: tải lại dữ liệu mới nhất và báo
                    TempData[AccountController.ErrorMessageKey] = "Dữ liệu vừa được người khác cập nhật, vui lòng kiểm tra lại rồi lưu";
                    return RedirectToAction(nameof(Edit), new { id });
                }
                catch (ApiException exception) when (ModelState.TryAddApiProblem(exception))
                {
                    // Lỗi đã nằm trong ModelState, hiển thị lại form
                }
            }

            return View(model);
        }

        // FR-PRJ-03
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> ChangeStatus(int id, ProjectStatus? status, string? eTag)
        {
            if (status == null || string.IsNullOrEmpty(eTag))
            {
                return Task.FromResult<IActionResult>(RedirectToAction(nameof(Details), new { id }));
            }

            return RunAsync(id, nameof(Details),
                () => _apiClient.PatchAsync<ProjectDTO>($"projects/{id}/status", new ChangeProjectStatusRequestDTO { Status = status }, eTag),
                "Đã đổi trạng thái dự án");
        }

        // FR-PRJ-07
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Archive(int id, string? eTag)
        {
            return ArchiveAsync(id, eTag, "archive", "Đã lưu trữ dự án");
        }

        // Bỏ lưu trữ dự án
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Unarchive(int id, string? eTag)
        {
            return ArchiveAsync(id, eTag, "unarchive", "Đã bỏ lưu trữ dự án");
        }

        // FR-PRJ-04: màn hình thành viên, có ô tìm người để thêm; chỉ trưởng dự án và Admin
        [HttpGet]
        public async Task<IActionResult> Members(int id, string? keyword)
        {
            var result = await GetProjectOrNullAsync(id);
            if (result == null)
            {
                return NotFound();
            }

            var project = result.Value;
            if (!project.CanManage)
            {
                return StatusCode(StatusCodes.Status403Forbidden);
            }

            var candidates = new List<UserDTO>();
            if (!project.IsArchived && !string.IsNullOrWhiteSpace(keyword))
            {
                var url = QueryHelpers.AddQueryString("users", new Dictionary<string, string?>
                {
                    ["keyword"] = keyword.Trim(),
                    ["isActive"] = "true",
                    ["pageSize"] = (CandidateCount + project.Members.Count).ToString()
                });
                var users = await _apiClient.GetAsync<PagedResultDTO<UserDTO>>(url);
                var memberIds = project.Members.Select(m => m.UserId).ToHashSet();
                candidates = users.Items.Where(u => !memberIds.Contains(u.Id)).Take(CandidateCount).ToList();
            }

            return View(new ProjectMembersViewModel { Project = project, Keyword = keyword, Candidates = candidates });
        }

        // Thêm một người vào dự án với vai trò đã chọn
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> AddMember(int id, int userId, ProjectRole role)
        {
            return RunAsync(id, nameof(Members),
                () => _apiClient.PostAsync<List<ProjectMemberDTO>>($"projects/{id}/members",
                    new AddProjectMembersRequestDTO { UserIds = new List<int> { userId }, ProjectRole = role }),
                "Đã thêm thành viên");
        }

        // Đổi vai trò của một thành viên
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> ChangeMemberRole(int id, int userId, ProjectRole role)
        {
            return RunAsync(id, nameof(Members),
                () => _apiClient.PutAsync<List<ProjectMemberDTO>>($"projects/{id}/members/{userId}",
                    new ChangeProjectMemberRoleRequestDTO { ProjectRole = role }),
                "Đã đổi vai trò thành viên");
        }

        // Trang xác nhận: không dùng hộp thoại của trình duyệt để dùng được tốt trên điện thoại
        [HttpGet]
        public async Task<IActionResult> RemoveMember(int id, int userId)
        {
            var result = await GetProjectOrNullAsync(id);
            var member = result?.Value.Members.FirstOrDefault(m => m.UserId == userId);
            if (result == null || member == null)
            {
                return NotFound();
            }
            if (!result.Value.CanManage)
            {
                return StatusCode(StatusCodes.Status403Forbidden);
            }

            return View(new ProjectMemberConfirmViewModel
            {
                ProjectId = id,
                UserId = userId,
                ProjectName = result.Value.Name,
                MemberName = member.FullName
            });
        }

        // Xóa thành viên sau khi đã xác nhận ở trang trước
        [HttpPost]
        [ActionName("RemoveMember")]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> RemoveMemberConfirmed(int id, int userId)
        {
            return RunAsync(id, nameof(Members), () => _apiClient.DeleteAsync($"projects/{id}/members/{userId}"), "Đã xóa thành viên");
        }

        // Dùng chung cho lưu trữ và bỏ lưu trữ: gọi API theo path, bắt buộc có ETag
        private Task<IActionResult> ArchiveAsync(int id, string? eTag, string path, string successMessage)
        {
            if (string.IsNullOrEmpty(eTag))
            {
                return Task.FromResult<IActionResult>(RedirectToAction(nameof(Details), new { id }));
            }

            return RunAsync(id, nameof(Details), () => _apiClient.PostAsync<ProjectDTO>($"projects/{id}/{path}", null, eTag), successMessage);
        }

        // Thao tác ghi: thành công thì báo; lỗi nghiệp vụ (409, 412, 403 FORBIDDEN...) thì báo ngay trên trang đích
        private async Task<IActionResult> RunAsync(int id, string redirectAction, Func<Task> action, string successMessage)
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
                TempData[AccountController.ErrorMessageKey] = exception.Code == ErrorCodes.ConcurrencyConflict
                    ? "Dự án vừa được người khác cập nhật, vui lòng kiểm tra lại rồi thao tác"
                    : exception.Problem.Detail ?? exception.Problem.Title;
            }
            return RedirectToAction(redirectAction, new { id });
        }

        // 400, 409, 412 và 403 FORBIDDEN là lỗi nghiệp vụ; PASSWORD_CHANGE_REQUIRED và 401 để bộ lọc chung xử lý
        private static bool IsBusinessError(ApiException exception)
        {
            return exception.Status is StatusCodes.Status400BadRequest or StatusCodes.Status409Conflict or StatusCodes.Status412PreconditionFailed
                || exception.Code == ErrorCodes.Forbidden;
        }

        // 404 (không tồn tại hoặc không xem được) trả null; 403 và các lỗi khác để bộ lọc chung xử lý
        private async Task<ApiResult<ProjectDTO>?> GetProjectOrNullAsync(int id)
        {
            try
            {
                return await _apiClient.GetWithETagAsync<ProjectDTO>($"projects/{id}");
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return null;
            }
        }

        // Đổi dữ liệu form sang yêu cầu gửi API
        private static SaveProjectRequestDTO ToRequest(ProjectFormViewModel model)
        {
            return new SaveProjectRequestDTO
            {
                Name = model.Name,
                Description = model.Description,
                StartDate = model.StartDate,
                EndDate = model.EndDate
            };
        }
    }
}
