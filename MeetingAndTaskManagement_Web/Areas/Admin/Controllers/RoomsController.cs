using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Rooms;
using MeetingAndTaskManagement_Contracts.Errors;
using MeetingAndTaskManagement_Web.ApiClients;
using MeetingAndTaskManagement_Web.Areas.Admin.Models;
using MeetingAndTaskManagement_Web.Controllers;
using MeetingAndTaskManagement_Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace MeetingAndTaskManagement_Web.Areas.Admin.Controllers
{
    // SCR-25: quản lý phòng họp (FR-ROOM-01, 02)
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class RoomsController : Controller
    {
        private const int PageSize = 10;

        // Mã lỗi nghiệp vụ -> trường trên form
        private static readonly Dictionary<string, string> FormFieldByCode = new()
        {
            [ErrorCodes.RoomNameExists] = nameof(RoomFormViewModel.Name)
        };

        private readonly ApiClient _apiClient;
        private readonly IWebHostEnvironment _environment;

        public RoomsController(ApiClient apiClient, IWebHostEnvironment environment)
        {
            _apiClient = apiClient;
            _environment = environment;
        }

        // Danh sách phòng họp: lọc theo từ khóa và trạng thái (đang hoạt động / ngừng), sắp theo tên, phân trang
        public async Task<IActionResult> Index([FromQuery] RoomFilterViewModel filter)
        {
            var query = new Dictionary<string, string?>
            {
                ["keyword"] = filter.Keyword,
                ["isActive"] = filter.Status switch { "active" => "true", "inactive" => "false", _ => null },
                ["page"] = Math.Max(filter.Page, 1).ToString(),
                ["pageSize"] = PageSize.ToString(),
                ["sortBy"] = "name"
            };
            var url = QueryHelpers.AddQueryString("rooms", query.Where(p => !string.IsNullOrWhiteSpace(p.Value)).ToDictionary(p => p.Key, p => p.Value));
            var result = await _apiClient.GetAsync<PagedResultDTO<RoomDTO>>(url);

            return View(new RoomListViewModel
            {
                Filter = filter,
                Rooms = result.Items,
                TotalItems = result.TotalItems,
                Pagination = new PaginationViewModel(result.Page, result.TotalPages, result.TotalItems, page =>
                    Url.Action(nameof(Index), new { filter.Keyword, filter.Status, page })!)
            });
        }

        // Mở form thêm phòng kèm danh sách thiết bị để tích chọn
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var model = new RoomFormViewModel();
            await FillEquipmentOptionsAsync(model);
            return View(model);
        }

        // Lưu phòng mới; lỗi từ API gắn vào ô tương ứng
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(RoomFormViewModel model)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    await _apiClient.PostAsync<RoomDTO>("rooms", ToRequest(model));
                    TempData[AccountController.SuccessMessageKey] = "Đã thêm phòng họp";
                    return RedirectToAction(nameof(Index));
                }
                catch (ApiException exception) when (ModelState.TryAddApiProblem(exception, FormFieldByCode))
                {
                    // Lỗi đã nằm trong ModelState, hiển thị lại form
                }
            }

            await FillEquipmentOptionsAsync(model);
            return View(model);
        }

        // Mở form sửa phòng, nạp sẵn thông tin và thiết bị đã gán
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var room = await GetRoomOrNullAsync(id);
            if (room == null)
            {
                return NotFound();
            }

            var model = new RoomFormViewModel
            {
                Id = room.Id,
                Name = room.Name,
                Location = room.Location,
                Capacity = room.Capacity,
                ImageFile = room.ImageFile,
                SelectedEquipmentIds = room.Equipment.Select(e => e.Id).ToList()
            };
            await FillEquipmentOptionsAsync(model);
            return View(model);
        }

        // Lưu chỉnh sửa phòng
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, RoomFormViewModel model)
        {
            model.Id = id;
            if (ModelState.IsValid)
            {
                try
                {
                    await _apiClient.PutAsync<RoomDTO>($"rooms/{id}", ToRequest(model));
                    TempData[AccountController.SuccessMessageKey] = "Đã cập nhật phòng họp";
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

            await FillEquipmentOptionsAsync(model);
            return View(model);
        }

        // Kích hoạt lại phòng đã ngừng hoạt động
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Activate(int id)
        {
            return RunActionAsync(() => _apiClient.PostAsync($"rooms/{id}/activate"), "Đã kích hoạt phòng họp");
        }

        // Các trang xác nhận: không dùng hộp thoại của trình duyệt để dùng được tốt trên điện thoại
        [HttpGet]
        public Task<IActionResult> ConfirmDeactivate(int id)
        {
            return ConfirmAsync(id, nameof(Deactivate), "Ngừng hoạt động phòng họp", "Ngừng hoạt động", "btn-warning",
                "Phòng sẽ không còn được chọn cho cuộc họp mới. Có thể kích hoạt lại sau.");
        }

        // Ngừng hoạt động phòng: không còn được chọn cho cuộc họp mới
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Deactivate(int id)
        {
            return RunActionAsync(() => _apiClient.PostAsync($"rooms/{id}/deactivate"), "Đã ngừng hoạt động phòng họp");
        }

        // Trang xác nhận xóa phòng
        [HttpGet]
        public Task<IActionResult> Delete(int id)
        {
            return ConfirmAsync(id, nameof(DeleteConfirmed), "Xóa phòng họp", "Xóa", "btn-danger",
                "Chỉ xóa được phòng chưa từng có cuộc họp nào dùng. Phòng đã từng được dùng chỉ có thể ngừng hoạt động.");
        }

        // Xóa phòng sau khi xác nhận; phòng từng có cuộc họp dùng thì API từ chối
        [HttpPost]
        [ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> DeleteConfirmed(int id)
        {
            return RunActionAsync(() => _apiClient.DeleteAsync($"rooms/{id}"), "Đã xóa phòng họp");
        }

        // Thao tác không trả dữ liệu: thành công thì báo, lỗi nghiệp vụ (ROOM_IN_USE, ROOM_HAS_FUTURE_MEETINGS...) thì hiện ngay trên danh sách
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
            catch (ApiException exception) when (IsBusinessError(exception))
            {
                TempData[AccountController.ErrorMessageKey] = exception.Problem.Detail ?? exception.Problem.Title;
            }
            return RedirectToAction(nameof(Index));
        }

        // 400/409 và 403 FORBIDDEN là lỗi nghiệp vụ; PASSWORD_CHANGE_REQUIRED và 401 để bộ lọc chung xử lý
        private static bool IsBusinessError(ApiException exception)
        {
            return exception.Status is StatusCodes.Status400BadRequest or StatusCodes.Status409Conflict
                || exception.Code == ErrorCodes.Forbidden;
        }

        // Dựng trang xác nhận dùng chung (ngừng hoạt động, xóa); PostAction là action sẽ nhận form khi bấm nút
        private async Task<IActionResult> ConfirmAsync(int id, string postAction, string heading, string buttonText, string buttonClass, string message)
        {
            var room = await GetRoomOrNullAsync(id);
            if (room == null)
            {
                return NotFound();
            }

            return View("Confirm", new RoomActionConfirmViewModel
            {
                RoomId = id,
                RoomName = room.Name,
                Heading = heading,
                Message = message,
                ButtonText = buttonText,
                ButtonClass = buttonClass,
                PostAction = postAction
            });
        }

        // Lấy phòng từ API; 404 thì trả null
        private async Task<RoomDTO?> GetRoomOrNullAsync(int id)
        {
            try
            {
                return await _apiClient.GetAsync<RoomDTO>($"rooms/{id}");
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                return null;
            }
        }

        // Đổi dữ liệu form sang yêu cầu gửi API; sức chứa chưa nhập thì gửi 0 để API báo lỗi
        private static SaveRoomRequestDTO ToRequest(RoomFormViewModel model)
        {
            return new SaveRoomRequestDTO
            {
                Name = model.Name,
                Location = model.Location,
                Capacity = model.Capacity ?? 0,
                ImageFile = model.ImageFile,
                EquipmentIds = model.SelectedEquipmentIds
            };
        }

        // Thiết bị đang dùng, cộng thiết bị ngừng dùng mà phòng đã được gán (BR-ROOM-03: phòng đã gán vẫn giữ)
        private async Task FillEquipmentOptionsAsync(RoomFormViewModel model)
        {
            var equipment = await _apiClient.GetAsync<List<EquipmentDTO>>("equipment?includeInactive=true");
            model.EquipmentOptions = equipment
                .Where(e => e.IsActive || model.SelectedEquipmentIds.Contains(e.Id))
                .Select(e => new EquipmentOption { Id = e.Id, Name = e.Name, IsActive = e.IsActive })
                .ToList();
            // Ảnh có sẵn trong thư mục images/rooms của Web; nếu phòng đang dùng ảnh đã bị xóa khỏi thư mục thì vẫn giữ trong danh sách để không mất lựa chọn
            var imageFolder = Path.Combine(_environment.WebRootPath, "images", "rooms");
            model.ImageOptions = Directory.Exists(imageFolder)
                ? Directory.EnumerateFiles(imageFolder).Select(Path.GetFileName).OfType<string>()
                    .Where(name => new[] { ".webp", ".png", ".jpg", ".jpeg" }.Contains(Path.GetExtension(name).ToLowerInvariant()))
                    .OrderBy(name => name).ToList()
                : new List<string>();
            if (!string.IsNullOrEmpty(model.ImageFile) && !model.ImageOptions.Contains(model.ImageFile))
            {
                model.ImageOptions.Add(model.ImageFile);
            }
        }
    }
}
