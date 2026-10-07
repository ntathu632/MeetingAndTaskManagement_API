using MeetingAndTaskManagement_Contracts.DTO.Rooms;
using MeetingAndTaskManagement_Contracts.Errors;
using MeetingAndTaskManagement_Web.ApiClients;
using MeetingAndTaskManagement_Web.Areas.Admin.Models;
using MeetingAndTaskManagement_Web.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_Web.Areas.Admin.Controllers
{
    // SCR-30: quản lý danh mục thiết bị phòng họp (FR-ROOM-05)
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class EquipmentController : Controller
    {
        // Mã lỗi nghiệp vụ -> trường trên form
        private static readonly Dictionary<string, string> FormFieldByCode = new()
        {
            [ErrorCodes.EquipmentNameExists] = nameof(EquipmentFormViewModel.Name)
        };

        private readonly ApiClient _apiClient;

        public EquipmentController(ApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        // Danh mục nhỏ nên không phân trang; Admin thấy cả thiết bị đã ngừng dùng
        public async Task<IActionResult> Index()
        {
            return View(await _apiClient.GetAsync<List<EquipmentDTO>>("equipment?includeInactive=true"));
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View(new EquipmentFormViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(EquipmentFormViewModel model)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    await _apiClient.PostAsync<EquipmentDTO>("equipment", new SaveEquipmentRequestDTO { Name = model.Name });
                    TempData[AccountController.SuccessMessageKey] = "Đã thêm thiết bị";
                    return RedirectToAction(nameof(Index));
                }
                catch (ApiException exception) when (ModelState.TryAddApiProblem(exception, FormFieldByCode))
                {
                    // Lỗi đã nằm trong ModelState, hiển thị lại form
                }
            }

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var equipment = await GetEquipmentOrNullAsync(id);
            if (equipment == null)
            {
                return NotFound();
            }

            return View(new EquipmentFormViewModel { Id = equipment.Id, Name = equipment.Name });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, EquipmentFormViewModel model)
        {
            model.Id = id;
            if (ModelState.IsValid)
            {
                try
                {
                    await _apiClient.PutAsync<EquipmentDTO>($"equipment/{id}", new SaveEquipmentRequestDTO { Name = model.Name });
                    TempData[AccountController.SuccessMessageKey] = "Đã cập nhật thiết bị";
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

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Activate(int id)
        {
            return RunActionAsync(() => _apiClient.PostAsync($"equipment/{id}/activate"), "Đã cho dùng lại thiết bị");
        }

        // Trang xác nhận: không dùng hộp thoại của trình duyệt để dùng được tốt trên điện thoại
        [HttpGet]
        public async Task<IActionResult> ConfirmDeactivate(int id)
        {
            var equipment = await GetEquipmentOrNullAsync(id);
            if (equipment == null)
            {
                return NotFound();
            }

            return View("Confirm", new EquipmentActionConfirmViewModel
            {
                EquipmentId = id,
                EquipmentName = equipment.Name,
                Heading = "Ngừng dùng thiết bị",
                Message = "Thiết bị sẽ không còn để chọn cho phòng họp và bộ lọc tìm phòng. Các phòng đã gán thiết bị này vẫn giữ. Có thể cho dùng lại sau.",
                ButtonText = "Ngừng dùng",
                ButtonClass = "btn-warning",
                PostAction = nameof(Deactivate)
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Deactivate(int id)
        {
            return RunActionAsync(() => _apiClient.PostAsync($"equipment/{id}/deactivate"), "Đã ngừng dùng thiết bị");
        }

        private async Task<IActionResult> RunActionAsync(Func<Task> action, string successMessage)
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
            return RedirectToAction(nameof(Index));
        }

        private async Task<EquipmentDTO?> GetEquipmentOrNullAsync(int id)
        {
            try
            {
                return await _apiClient.GetAsync<EquipmentDTO>($"equipment/{id}");
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return null;
            }
        }
    }
}
