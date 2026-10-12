using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Auth;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using MeetingAndTaskManagement_Web.ApiClients;
using MeetingAndTaskManagement_Web.Areas.Admin.Models;
using MeetingAndTaskManagement_Web.Controllers;
using MeetingAndTaskManagement_Web.Models;
using MeetingAndTaskManagement_Web.Navigation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.AspNetCore.WebUtilities;
using System.Security.Claims;

namespace MeetingAndTaskManagement_Web.Areas.Admin.Controllers
{
    // SCR-23: quản lý người dùng (FR-USR-01 → 06, 12)
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class UsersController : Controller
    {
        private const int PageSize = 10;

        // Mã lỗi nghiệp vụ -> trường trên form
        private static readonly Dictionary<string, string> FormFieldByCode = new()
        {
            [ErrorCodes.EmailExists] = nameof(UserFormViewModel.Email),
            [ErrorCodes.DepartmentRequired] = nameof(UserFormViewModel.DepartmentId)
        };

        // Tệp import đang chờ Admin xác nhận được giữ ngắn hạn trong bộ nhớ, không ghi ra đĩa
        private const string ImportCachePrefix = "user-import:";
        private static readonly TimeSpan ImportCacheLifetime = TimeSpan.FromMinutes(30);

        private readonly ApiClient _apiClient;
        private readonly IMemoryCache _cache;

        public UsersController(ApiClient apiClient, IMemoryCache cache)
        {
            _apiClient = apiClient;
            _cache = cache;
        }

        private sealed record PendingImport(string Owner, string FileName, string ContentType, byte[] Content);

        private string CurrentOwner() => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.Identity?.Name ?? string.Empty;

        public async Task<IActionResult> Index([FromQuery] UserFilterViewModel filter)
        {
            // Chỉ nhận cột và chiều sắp xếp API hỗ trợ, giá trị lạ thì dùng mặc định
            filter.SortBy = filter.SortBy is "email" or "createdAt" ? filter.SortBy : "fullName";
            filter.SortDir = filter.SortDir == "desc" ? "desc" : "asc";
            var query = new Dictionary<string, string?>
            {
                ["keyword"] = filter.Keyword,
                ["departmentId"] = filter.DepartmentId?.ToString(),
                ["role"] = filter.Role,
                ["isActive"] = filter.Status switch { "active" => "true", "inactive" => "false", "pending" => "true", _ => null },
                ["mustChangePassword"] = filter.Status == "pending" ? "true" : null,
                ["page"] = Math.Max(filter.Page, 1).ToString(),
                ["pageSize"] = PageSize.ToString(),
                ["sortBy"] = filter.SortBy,
                ["sortDir"] = filter.SortDir
            };
            var url = QueryHelpers.AddQueryString("users", query.Where(p => !string.IsNullOrWhiteSpace(p.Value)).ToDictionary(p => p.Key, p => p.Value));
            var result = await _apiClient.GetAsync<PagedResultDTO<UserDTO>>(url);

            var tree = await _apiClient.GetAsync<List<DepartmentTreeNodeDTO>>("departments");
            return View(new UserListViewModel
            {
                Filter = filter,
                Users = result.Items,
                TotalItems = result.TotalItems,
                Pagination = new PaginationViewModel(result.Page, result.TotalPages, result.TotalItems, page =>
                    Url.Action(nameof(Index), new { filter.Keyword, filter.DepartmentId, filter.Role, filter.Status, filter.SortBy, filter.SortDir, page })!),
                DepartmentOptions = DepartmentSelectList.FromTree(tree),
                RoleOptions = RoleOptions()
            });
        }

        public async Task<IActionResult> Details(int id)
        {
            var user = await GetUserOrNullAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            ViewBag.RoleOptions = RoleOptions();
            // Việc người này đang nắm giữ (chỉ với tài khoản đang hoạt động); không có thì thôi, không chặn trang chi tiết
            if (user.IsActive == true && user.IsAnonymized != true)
            {
                try
                {
                    ViewBag.OpenItems = await _apiClient.GetAsync<UserOpenItemsDTO>($"users/{id}/open-items");
                }
                catch (ApiException)
                {
                    ViewBag.OpenItems = null;
                }
            }
            return View(user);
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var model = new UserFormViewModel();
            await FillOptionsAsync(model);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(UserFormViewModel model)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    var created = await _apiClient.PostAsync<UserCreatedDTO>("users", new CreateUserRequestDTO
                    {
                        FullName = model.FullName,
                        Email = model.Email,
                        PhoneNumber = model.PhoneNumber,
                        Position = model.Position,
                        DepartmentId = model.DepartmentId,
                        Role = model.Role ?? string.Empty
                    });

                    // Hiển thị thẳng trong phản hồi này, không lưu mật khẩu tạm ở bất kỳ đâu (chỉ hiện một lần)
                    return TemporaryPasswordView(new TemporaryPasswordViewModel
                    {
                        Heading = "Đã tạo tài khoản",
                        UserId = created.User.Id,
                        FullName = created.User.FullName,
                        Email = created.User.Email,
                        TemporaryPassword = created.TemporaryPassword,
                        EmailSent = created.EmailSent
                    });
                }
                catch (ApiException exception) when (ModelState.TryAddApiProblem(exception, FormFieldByCode))
                {
                    // Lỗi đã nằm trong ModelState, hiển thị lại form
                }
            }

            await FillOptionsAsync(model);
            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var user = await GetUserOrNullAsync(id);
            if (user == null || user.IsAnonymized == true)
            {
                return NotFound();
            }

            var model = new UserFormViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                Position = user.Position,
                DepartmentId = user.DepartmentId,
                Role = user.Role
            };
            await FillOptionsAsync(model);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, UserFormViewModel model)
        {
            model.Id = id;
            if (ModelState.IsValid)
            {
                try
                {
                    await _apiClient.PutAsync<UserDTO>($"users/{id}", new SaveUserRequestDTO
                    {
                        FullName = model.FullName,
                        Email = model.Email,
                        PhoneNumber = model.PhoneNumber,
                        Position = model.Position,
                        DepartmentId = model.DepartmentId
                    });
                    TempData[AccountController.SuccessMessageKey] = "Đã cập nhật tài khoản";
                    return RedirectToAction(nameof(Details), new { id });
                }
                catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
                {
                    return NotFound();
                }
                catch (ApiException exception) when (ModelState.TryAddApiProblem(exception, FormFieldByCode))
                {
                    // Lỗi đã nằm trong ModelState, hiển thị lại form
                }
            }

            await FillOptionsAsync(model);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Activate(int id)
        {
            return RunActionAsync(id, () => _apiClient.PostAsync($"users/{id}/activate"), "Đã kích hoạt tài khoản");
        }

        // FR-USR-04: xác nhận trước khi đổi vai trò vì người này bị đăng xuất khỏi mọi thiết bị
        [HttpGet]
        public async Task<IActionResult> ConfirmChangeRole(int id, string? role)
        {
            var user = await GetUserOrNullAsync(id);
            if (user == null || user.IsAnonymized == true)
            {
                return NotFound();
            }

            var options = RoleOptions();
            if (string.IsNullOrWhiteSpace(role) || options.All(o => o.Value != role))
            {
                return RedirectToAction(nameof(Details), new { id });
            }
            if (role == user.Role)
            {
                TempData[AccountController.SuccessMessageKey] = "Người này đã có vai trò đó";
                return RedirectToAction(nameof(Details), new { id });
            }

            return View("ConfirmRole", new UserRoleConfirmViewModel
            {
                UserId = id,
                UserName = user.FullName,
                CurrentRole = user.Role ?? string.Empty,
                NewRole = role
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> ChangeRole(int id, string role)
        {
            return RunActionAsync(id, () => _apiClient.PutAsync<UserDTO>($"users/{id}/role", new ChangeRoleRequestDTO { Role = role ?? string.Empty }),
                "Đã đổi vai trò, người dùng sẽ phải đăng nhập lại");
        }

        [HttpGet]
        public Task<IActionResult> ConfirmDeactivate(int id)
        {
            return ConfirmAsync(id, nameof(Deactivate), "Vô hiệu hóa tài khoản", "Vô hiệu hóa", "btn-danger",
                "Người này sẽ bị đăng xuất khỏi mọi thiết bị và không đăng nhập được nữa. Có thể kích hoạt lại sau.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Deactivate(int id)
        {
            return RunActionAsync(id, () => _apiClient.PostAsync($"users/{id}/deactivate"), "Đã vô hiệu hóa tài khoản");
        }

        // Xuất Excel danh sách người dùng theo bộ lọc đang xem, mỗi phòng ban một sheet
        [HttpGet]
        public async Task<IActionResult> Export([FromQuery] UserFilterViewModel filter)
        {
            var query = new Dictionary<string, string?>
            {
                ["keyword"] = filter.Keyword,
                ["departmentId"] = filter.DepartmentId?.ToString(),
                ["role"] = filter.Role,
                ["isActive"] = filter.Status switch { "active" => "true", "inactive" => "false", "pending" => "true", _ => null },
                ["mustChangePassword"] = filter.Status == "pending" ? "true" : null
            };
            var url = QueryHelpers.AddQueryString("users/export", query.Where(p => !string.IsNullOrWhiteSpace(p.Value)).ToDictionary(p => p.Key, p => p.Value));
            var file = await _apiClient.DownloadFileAsync(url);
            return File(file.Content, file.ContentType, file.FileName);
        }

        // FR-USR-08: import tài khoản từ Excel
        [HttpGet]
        public IActionResult Import()
        {
            return View(new UserImportViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Import(IFormFile? file)
        {
            var model = new UserImportViewModel();
            if (file == null || file.Length == 0)
            {
                ModelState.AddModelError(string.Empty, "Vui lòng chọn tệp Excel (.xlsx)");
                return View(model);
            }

            try
            {
                using var buffer = new MemoryStream();
                await file.CopyToAsync(buffer);
                var content = buffer.ToArray();
                // Bước 1: chỉ đọc và kiểm tra, chưa tạo tài khoản nào
                model.Preview = await _apiClient.PostFileAsync<UserImportPreviewDTO>("users/import/preview", new Dictionary<string, string>(),
                    "file", file.FileName, file.ContentType, content);
                model.FileName = file.FileName;
                model.PreviewToken = Guid.NewGuid().ToString("N");
                _cache.Set(ImportCachePrefix + model.PreviewToken, new PendingImport(CurrentOwner(), file.FileName, file.ContentType, content), ImportCacheLifetime);
            }
            catch (ApiException exception) when (IsBusinessError(exception))
            {
                ModelState.AddModelError(string.Empty, exception.Problem.Detail ?? exception.Problem.Title);
            }

            return View(model);
        }

        // Bước 2: Admin xác nhận, tạo tài khoản từ chính tệp đã xem trước (API kiểm tra lại từng dòng)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ImportConfirm(string? token)
        {
            var model = new UserImportViewModel();
            var key = ImportCachePrefix + token;
            if (string.IsNullOrEmpty(token) || !_cache.TryGetValue(key, out PendingImport? pending) || pending == null || pending.Owner != CurrentOwner())
            {
                ModelState.AddModelError(string.Empty, "Phiên xem trước đã hết hạn, vui lòng chọn lại tệp");
                return View(nameof(Import), model);
            }

            try
            {
                model.Result = await _apiClient.PostFileAsync<UserImportResultDTO>("users/import", new Dictionary<string, string>(),
                    "file", pending.FileName, pending.ContentType, pending.Content);
                _cache.Remove(key);
            }
            catch (ApiException exception) when (IsBusinessError(exception))
            {
                ModelState.AddModelError(string.Empty, exception.Problem.Detail ?? exception.Problem.Title);
            }

            return View(nameof(Import), model);
        }

        // FR-USR-07: xem việc còn tồn và chọn người nhận trước khi vô hiệu hóa
        [HttpGet]
        public async Task<IActionResult> Transfer(int id)
        {
            var model = await BuildTransferModelAsync(id, new TransferUserRequestDTO());
            return model == null ? NotFound() : View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Transfer(int id, [Bind(Prefix = "Form")] TransferUserRequestDTO form)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    var result = await _apiClient.PostAsync<TransferUserResultDTO>($"users/{id}/transfer", form);
                    TempData[AccountController.SuccessMessageKey] =
                        $"Đã chuyển giao: {result.TasksTransferred} công việc, {result.ProjectsTransferred} dự án, {result.MeetingsTransferred} cuộc họp chuyển người tổ chức, {result.MeetingsCancelled} cuộc họp hủy, {result.DraftsDeleted} bản nháp xóa";
                    return RedirectToAction(nameof(Details), new { id });
                }
                catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
                {
                    return NotFound();
                }
                catch (ApiException exception) when (IsBusinessError(exception))
                {
                    ModelState.AddModelError(string.Empty, exception.Problem.Detail ?? exception.Problem.Title ?? "Không chuyển giao được");
                }
            }

            var model = await BuildTransferModelAsync(id, form);
            return model == null ? NotFound() : View(model);
        }

        private async Task<UserTransferViewModel?> BuildTransferModelAsync(int id, TransferUserRequestDTO form)
        {
            var user = await GetUserOrNullAsync(id);
            if (user == null || user.IsAnonymized == true)
            {
                return null;
            }

            var items = await _apiClient.GetAsync<UserOpenItemsDTO>($"users/{id}/open-items");
            var users = await _apiClient.GetAsync<PagedResultDTO<UserDTO>>("users?isActive=true&pageSize=100&sortBy=fullName");
            return new UserTransferViewModel
            {
                UserId = id,
                UserName = user.FullName,
                Items = items,
                Form = form,
                Recipients = users.Items.Where(u => u.Id != id)
                    .Select(u => new SelectListItem($"{u.FullName} ({u.Email})", u.Id.ToString())).ToList()
            };
        }

        [HttpGet]
        public Task<IActionResult> ConfirmAnonymize(int id)
        {
            return ConfirmAsync(id, nameof(Anonymize), "Ẩn danh hóa tài khoản", "Ẩn danh hóa", "btn-danger",
                "Họ tên, email, số điện thoại, chức danh và mật khẩu của người này sẽ bị xóa vĩnh viễn. Dữ liệu cuộc họp và công việc được giữ lại. Không thể hoàn tác.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Anonymize(int id)
        {
            return RunActionAsync(id, () => _apiClient.PostAsync($"users/{id}/anonymize"), "Đã ẩn danh hóa tài khoản");
        }

        [HttpGet]
        public Task<IActionResult> ConfirmResetPassword(int id)
        {
            return ConfirmAsync(id, nameof(ResetPassword), "Đặt lại mật khẩu", "Đặt lại mật khẩu", "btn-warning",
                "Hệ thống tạo mật khẩu tạm mới, gửi email cho người này và đăng xuất họ khỏi mọi thiết bị. Mật khẩu cũ không dùng được nữa.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(int id)
        {
            var user = await GetUserOrNullAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            try
            {
                var result = await _apiClient.PostAsync<TemporaryPasswordDTO>($"users/{id}/reset-password");
                return TemporaryPasswordView(new TemporaryPasswordViewModel
                {
                    Heading = "Đã đặt lại mật khẩu",
                    UserId = id,
                    FullName = user.FullName,
                    Email = user.Email,
                    TemporaryPassword = result.TemporaryPassword,
                    EmailSent = result.EmailSent
                });
            }
            catch (ApiException exception) when (IsBusinessError(exception))
            {
                TempData[AccountController.ErrorMessageKey] = exception.Problem.Detail ?? exception.Problem.Title;
                return RedirectToAction(nameof(Details), new { id });
            }
        }

        // Thao tác không trả dữ liệu: thành công thì báo, lỗi nghiệp vụ (LAST_ADMIN, tự vô hiệu mình...) thì hiện ngay trên trang chi tiết
        private async Task<IActionResult> RunActionAsync(int id, Func<Task> action, string successMessage)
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
                TempData[AccountController.ErrorMessageKey] = exception.Problem.Detail ?? exception.Problem.Title;
            }
            return RedirectToAction(nameof(Details), new { id });
        }

        // 400/409 và 403 FORBIDDEN là lỗi nghiệp vụ; PASSWORD_CHANGE_REQUIRED và 401 để bộ lọc chung xử lý
        private static bool IsBusinessError(ApiException exception)
        {
            return exception.Status is StatusCodes.Status400BadRequest or StatusCodes.Status409Conflict
                || exception.Code == ErrorCodes.Forbidden;
        }

        private async Task<IActionResult> ConfirmAsync(int id, string postAction, string heading, string buttonText, string buttonClass, string message)
        {
            var user = await GetUserOrNullAsync(id);
            if (user == null || user.IsAnonymized == true)
            {
                return NotFound();
            }

            return View("Confirm", new UserActionConfirmViewModel
            {
                UserId = id,
                UserName = user.FullName,
                Heading = heading,
                Message = message,
                ButtonText = buttonText,
                ButtonClass = buttonClass,
                PostAction = postAction
            });
        }

        private IActionResult TemporaryPasswordView(TemporaryPasswordViewModel model)
        {
            Response.Headers.CacheControl = "no-store";
            return View("TemporaryPassword", model);
        }

        private async Task<UserDTO?> GetUserOrNullAsync(int id)
        {
            try
            {
                return await _apiClient.GetAsync<UserDTO>($"users/{id}");
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return null;
            }
        }

        private async Task FillOptionsAsync(UserFormViewModel model)
        {
            var tree = await _apiClient.GetAsync<List<DepartmentTreeNodeDTO>>("departments");
            model.DepartmentOptions = DepartmentSelectList.FromTree(tree);
            model.RoleOptions = RoleOptions();
        }

        private static List<SelectListItem> RoleOptions()
        {
            return Enum.GetValues<Role>()
                .Select(role => new SelectListItem(MenuBuilder.RoleDisplayName(role.ToString()), role.ToString()))
                .ToList();
        }
    }
}
