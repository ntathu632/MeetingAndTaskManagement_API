using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Errors;
using MeetingAndTaskManagement_Web.Models;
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

        // Cây phòng ban dạng bảng, có phân trang theo phòng ban gốc. Số người của mỗi phòng ban đếm bằng cách gọi API người dùng với pageSize=1 rồi lấy TotalItems
        public async Task<IActionResult> Index()
        {
            var tree = await _apiClient.GetAsync<List<DepartmentTreeNodeDTO>>("departments");
            // Số người đang hoạt động của từng phòng ban (thành viên trực tiếp), đếm bằng lọc theo phòng ban của API
            var counts = new Dictionary<int, int>();
            var totalDepartments = Flatten(tree).Count;
            var (roots, pagination) = ListPaging.Slice(tree, Request);
            foreach (var node in Flatten(roots))
            {
                var result = await _apiClient.GetAsync<PagedResultDTO<UserDTO>>($"users?pageSize=1&isActive=true&departmentId={node.Id}");
                counts[node.Id] = result.TotalItems;
            }

            ViewBag.MemberCounts = counts;
            ViewBag.TotalDepartments = totalDepartments;
            ViewBag.Pagination = pagination;
            return View(roots);
        }

        // Chi tiết phòng ban: thông tin, danh sách thành viên (phân trang riêng bằng tham số memberPage) và các phòng ban con
        public async Task<IActionResult> Details(int id)
        {
            var department = await GetDepartmentOrNotFoundAsync(id);
            if (department == null)
            {
                return NotFound();
            }

            var members = await _apiClient.GetAsync<List<DepartmentMemberDTO>>($"departments/{id}/members");
            ViewBag.Members = members;
            var (pagedMembers, memberPagination) = ListPaging.Slice(members, Request, "memberPage");
            ViewBag.PagedMembers = pagedMembers;
            ViewBag.MemberPagination = memberPagination;
            ViewBag.Children = FindNode(await _apiClient.GetAsync<List<DepartmentTreeNodeDTO>>("departments"), id)?.Children ?? new List<DepartmentTreeNodeDTO>();
            return View(department);
        }

        // parentId: tạo nhanh phòng ban con từ cây phòng ban
        [HttpGet]
        public async Task<IActionResult> Create(int? parentId)
        {
            var model = new DepartmentFormViewModel { ParentId = parentId };
            await FillOptionsAsync(model);
            return View(model);
        }
        // Lưu phòng ban mới; lỗi từ API (trùng mã...) gắn vào ô tương ứng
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

        // Mở form sửa phòng ban, nạp sẵn dữ liệu hiện tại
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

        // Lưu chỉnh sửa phòng ban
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
            if (department == null)
            {
                return NotFound();
            }

            await LoadDeleteInfoAsync(id);
            return View(department);
        }

        // BR-USR-04: số thành viên đang hoạt động và số phòng ban con quyết định có xóa được không (API vẫn kiểm tra lại)
        private async Task LoadDeleteInfoAsync(int id)
        {
            var members = await _apiClient.GetAsync<List<DepartmentMemberDTO>>($"departments/{id}/members");
            ViewBag.ActiveMembers = members.Count(m => m.IsActive);
            ViewBag.ChildCount = FindNode(await _apiClient.GetAsync<List<DepartmentTreeNodeDTO>>("departments"), id)?.Children.Count ?? 0;
        }

        // Xóa phòng ban sau khi xác nhận. Còn thành viên hoặc phòng ban con thì API từ chối, hiện lại trang chi tiết kèm lý do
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
                if (department == null)
                {
                    return NotFound();
                }

                await LoadDeleteInfoAsync(id);
                return View(department);
            }

            TempData[AccountController.SuccessMessageKey] = "Đã xóa phòng ban";
            return RedirectToAction(nameof(Index));
        }

        // Trải cây phòng ban thành danh sách phẳng bằng đệ quy (nút cha trước, con sau)
        private static List<DepartmentTreeNodeDTO> Flatten(List<DepartmentTreeNodeDTO> nodes)
        {
            var result = new List<DepartmentTreeNodeDTO>();
            foreach (var node in nodes)
            {
                result.Add(node);
                result.AddRange(Flatten(node.Children));
            }
            return result;
        }

        // Tìm một phòng ban trong cây theo Id
        private static DepartmentTreeNodeDTO? FindNode(List<DepartmentTreeNodeDTO> nodes, int id)
        {
            return Flatten(nodes).FirstOrDefault(n => n.Id == id);
        }

        // Lấy phòng ban từ API; 404 thì trả null để action trả NotFound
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

        // Đổi dữ liệu form sang yêu cầu gửi API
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
