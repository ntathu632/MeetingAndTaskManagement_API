using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Rooms;
using MeetingAndTaskManagement_Contracts.Errors;
using MeetingAndTaskManagement_Web.Models;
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

        // Danh mục nhỏ nên không phân trang; Admin thấy cả thiết bị đã ngừng dùng, kèm các phòng đang gán thiết bị
        public async Task<IActionResult> Index()
        {
            var equipment = await _apiClient.GetAsync<List<EquipmentDTO>>("equipment?includeInactive=true");
            ViewBag.RoomsByEquipment = await GetRoomsByEquipmentAsync();
            var (items, pagination) = ListPaging.Slice(equipment, Request);
            ViewBag.Pagination = pagination;
            return View(items);
        }

        // Thiết bị -> danh sách phòng đang gán (RoomDTO.Equipment gồm cả thiết bị đã ngừng dùng nếu phòng gán từ trước)
        private async Task<Dictionary<int, List<string>>> GetRoomsByEquipmentAsync()
        {
            var rooms = await _apiClient.GetAsync<PagedResultDTO<RoomDTO>>($"rooms?pageSize={RoomQueryDTO.MaxPageSize}&sortBy=name");
            return rooms.Items
                .SelectMany(room => room.Equipment.Select(item => (item.Id, room.Name)))
                .GroupBy(pair => pair.Id)
                .ToDictionary(group => group.Key, group => group.Select(pair => pair.Name).ToList());
        }

        // Mở form thêm thiết bị trống
        [HttpGet]
        public IActionResult Create()
        {
            return View(new EquipmentFormViewModel());
        }

        // Lưu thiết bị mới; trùng tên thì lỗi hiện ở form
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

        // Mở form đổi tên thiết bị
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

        // Lưu tên thiết bị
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

        // Cho dùng lại thiết bị đã ngưng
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

            var roomCount = (await GetRoomsByEquipmentAsync()).GetValueOrDefault(id)?.Count ?? 0;
            var usage = roomCount == 0 ? "Hiện chưa phòng nào gán thiết bị này." : $"Hiện có {roomCount} phòng đang gán thiết bị này.";

            return View("Confirm", new EquipmentActionConfirmViewModel
            {
                EquipmentId = id,
                EquipmentName = equipment.Name,
                Heading = "Ngừng dùng thiết bị",
                Message = $"Thiết bị sẽ không còn để chọn cho phòng họp và bộ lọc tìm phòng. Các phòng đã gán thiết bị này vẫn giữ. Có thể cho dùng lại sau. {usage}",
                ButtonText = "Ngừng dùng",
                ButtonClass = "btn-warning",
                PostAction = nameof(Deactivate)
            });
        }

        // Ngưng dùng thiết bị (không xóa, các phòng đang gắn vẫn giữ lịch sử)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Deactivate(int id)
        {
            return RunActionAsync(() => _apiClient.PostAsync($"equipment/{id}/deactivate"), "Đã ngừng dùng thiết bị");
        }

        // Chạy một thao tác lên thiết bị, báo thành công rồi về danh sách; 404 thì trả NotFound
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

        // Lấy thiết bị từ API; 404 thì trả null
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
