using MeetingAndTaskManagement_Contracts.DTO.Labels;
using MeetingAndTaskManagement_Contracts.Errors;
using MeetingAndTaskManagement_Web.Models;
using MeetingAndTaskManagement_Web.ApiClients;
using MeetingAndTaskManagement_Web.Areas.Admin.Models;
using MeetingAndTaskManagement_Web.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_Web.Areas.Admin.Controllers
{
    // SCR-26: quản lý danh mục nhãn công việc (FR-TSK-15)
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class LabelsController : Controller
    {
        // Mã lỗi nghiệp vụ -> trường trên form
        private static readonly Dictionary<string, string> FormFieldByCode = new()
        {
            [ErrorCodes.LabelNameExists] = nameof(LabelFormViewModel.Name)
        };

        private readonly ApiClient _apiClient;

        public LabelsController(ApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        // Danh sách nhãn công việc, phân trang ở phía Web
        public async Task<IActionResult> Index()
        {
            var (items, pagination) = ListPaging.Slice(await _apiClient.GetAsync<List<LabelDTO>>("labels"), Request);
            ViewBag.Pagination = pagination;
            return View(items);
        }

        // Mở form thêm nhãn trống
        [HttpGet]
        public IActionResult Create()
        {
            return View(new LabelFormViewModel());
        }

        // Lưu nhãn mới (tên và màu)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(LabelFormViewModel model)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    await _apiClient.PostAsync<LabelDTO>("labels", new SaveLabelRequestDTO { Name = model.Name, Color = model.Color });
                    TempData[AccountController.SuccessMessageKey] = "Đã thêm nhãn";
                    return RedirectToAction(nameof(Index));
                }
                catch (ApiException exception) when (ModelState.TryAddApiProblem(exception, FormFieldByCode))
                {
                    // Lỗi đã nằm trong ModelState, hiển thị lại form
                }
            }

            return View(model);
        }

        // Mở form sửa nhãn; API không có endpoint lấy một nhãn nên tìm trong danh sách
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var label = (await _apiClient.GetAsync<List<LabelDTO>>("labels")).FirstOrDefault(l => l.Id == id);
            if (label == null)
            {
                return NotFound();
            }

            return View(new LabelFormViewModel { Id = label.Id, Name = label.Name, Color = label.Color });
        }

        // Lưu nhãn đã sửa
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, LabelFormViewModel model)
        {
            model.Id = id;
            if (ModelState.IsValid)
            {
                try
                {
                    await _apiClient.PutAsync<LabelDTO>($"labels/{id}", new SaveLabelRequestDTO { Name = model.Name, Color = model.Color });
                    TempData[AccountController.SuccessMessageKey] = "Đã cập nhật nhãn";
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

            return View(model);
        }

        // FR-TSK-15: trang xác nhận xóa (xóa mềm, công việc không còn hiển thị nhãn này)
        [HttpGet]
        public async Task<IActionResult> ConfirmDelete(int id)
        {
            var label = (await _apiClient.GetAsync<List<LabelDTO>>("labels")).FirstOrDefault(l => l.Id == id);
            return label == null ? NotFound() : View("ConfirmDelete", label);
        }

        // Xóa mềm: công việc không còn hiển thị nhãn này
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                await _apiClient.DeleteAsync($"labels/{id}");
                TempData[AccountController.SuccessMessageKey] = "Đã xóa nhãn";
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return NotFound();
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
