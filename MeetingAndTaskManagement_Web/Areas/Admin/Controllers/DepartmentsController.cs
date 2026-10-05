using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Errors;
using MeetingAndTaskManagement_Web.ApiClients;
using MeetingAndTaskManagement_Web.Areas.Admin.Models;
using MeetingAndTaskManagement_Web.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MeetingAndTaskManagement_Web.Areas.Admin.Controllers
{
    // SCR-24: quản lý phòng ban (FR-USR-09, 10, 11)
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class DepartmentsController : Controller
    {
        // Mã lỗi nghiệp vụ -> trường trên form
        private static readonly Dictionary<string, string> FormFieldByCode = new()
        {
            [ErrorCodes.DepartmentCodeExists] = nameof(DepartmentFormViewModel.Code),
            [ErrorCodes.InvalidParentDepartment] = nameof(DepartmentFormViewModel.ParentId),
            [ErrorCodes.UserInactive] = nameof(DepartmentFormViewModel.ManagerId)
        };

        private readonly ApiClient _apiClient;

        public DepartmentsController(ApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        public async Task<IActionResult> Index()
        {
            return View(await _apiClient.GetAsync<List<DepartmentTreeNodeDTO>>("departments"));
        }

        public async Task<IActionResult> Details(int id)
        {
            var department = await GetDepartmentOrNotFoundAsync(id);
            if (department == null)
            {
                return NotFound();
            }

            ViewBag.Members = await _apiClient.GetAsync<List<DepartmentMemberDTO>>($"departments/{id}/members");
            return View(department);
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var model = new DepartmentFormViewModel();
            await FillOptionsAsync(model);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(DepartmentFormViewModel model)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    await _apiClient.PostAsync<DepartmentDTO>("departments", ToRequest(model));
                    TempData[AccountController.SuccessMessageKey] = "Đã thêm phòng ban";
                    return RedirectToAction(nameof(Index));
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
            var department = await GetDepartmentOrNotFoundAsync(id);
            if (department == null)
            {
                return NotFound();
            }

            var model = new DepartmentFormViewModel
            {
                Id = department.Id,
                Code = department.Code,
                Name = department.Name,
                Description = department.Description,
                ParentId = department.ParentId,
                ManagerId = department.ManagerId
            };
            await FillOptionsAsync(model);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, DepartmentFormViewModel model)
        {
            model.Id = id;
            if (ModelState.IsValid)
            {
                try
                {
                    await _apiClient.PutAsync<DepartmentDTO>($"departments/{id}", ToRequest(model));
                    TempData[AccountController.SuccessMessageKey] = "Đã cập nhật phòng ban";
                    return RedirectToAction(nameof(Index));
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

        // Trang xác nhận xóa: không dùng hộp thoại của trình duyệt để dùng được tốt trên điện thoại
        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var department = await GetDepartmentOrNotFoundAsync(id);
            return department == null ? NotFound() : View(department);
        }

        [HttpPost]
        [ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            try
            {
                await _apiClient.DeleteAsync($"departments/{id}");
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return NotFound();
            }
            catch (ApiException exception) when (exception.Code == ErrorCodes.DepartmentNotEmpty)
            {
                // BR-USR-04: còn thành viên hoặc phòng ban con
                ModelState.AddModelError(string.Empty, exception.Problem.Title);
                var department = await GetDepartmentOrNotFoundAsync(id);
                return department == null ? NotFound() : View(department);
            }

            TempData[AccountController.SuccessMessageKey] = "Đã xóa phòng ban";
            return RedirectToAction(nameof(Index));
        }

        private async Task<DepartmentDTO?> GetDepartmentOrNotFoundAsync(int id)
        {
            try
            {
                return await _apiClient.GetAsync<DepartmentDTO>($"departments/{id}");
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return null;
            }
        }

        private static SaveDepartmentRequestDTO ToRequest(DepartmentFormViewModel model)
        {
            return new SaveDepartmentRequestDTO
            {
                Code = model.Code,
                Name = model.Name,
                Description = model.Description,
                ParentId = model.ParentId,
                ManagerId = model.ManagerId
            };
        }

        // Ô chọn phòng ban cha (bỏ chính nó và con cháu khi sửa) và trưởng phòng (người đang hoạt động)
        private async Task FillOptionsAsync(DepartmentFormViewModel model)
        {
            var tree = await _apiClient.GetAsync<List<DepartmentTreeNodeDTO>>("departments");
            model.ParentOptions = DepartmentSelectList.FromTree(tree, model.Id);

            // Giới hạn 100 người của API; khi cần nhiều hơn sẽ có ô chọn có tìm kiếm (_UserPicker)
            var users = await _apiClient.GetAsync<PagedResultDTO<UserDTO>>(
                $"users?isActive=true&pageSize={UserQueryDTO.MaxPageSize}&sortBy=fullName");
            model.ManagerOptions = users.Items
                .Select(u => new SelectListItem($"{u.FullName} ({u.Email})", u.Id.ToString()))
                .ToList();
        }
    }
}
