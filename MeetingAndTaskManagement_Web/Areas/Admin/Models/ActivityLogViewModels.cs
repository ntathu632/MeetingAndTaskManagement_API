using MeetingAndTaskManagement_Contracts.DTO.System;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Web.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MeetingAndTaskManagement_Web.Areas.Admin.Models
{
    // Bộ lọc của SCR-27; giữ nguyên khi chuyển trang
    public class ActivityLogFilterViewModel
    {
        public int? UserId { get; set; }
        // Tìm người thực hiện theo họ tên hoặc email
        public string? Search { get; set; }
        public int? DepartmentId { get; set; }
        public string? Action { get; set; }

        // "true" | "false" | rỗng = tất cả
        public string? AdminOverride { get; set; }
        public DateOnly? From { get; set; }
        public DateOnly? To { get; set; }
        public int Page { get; set; } = 1;
    }

    public class ActivityLogListViewModel
    {
        public ActivityLogFilterViewModel Filter { get; set; } = new();
        public List<ActivityLogDTO> Logs { get; set; } = new();
        public PaginationViewModel Pagination { get; set; } = null!;
        // Người đang được lọc theo UserId (hiện tên và phòng ban cạnh bộ lọc)
        public UserDTO? SelectedUser { get; set; }
        public List<SelectListItem> ActionOptions { get; set; } = new();
        public List<SelectListItem> DepartmentOptions { get; set; } = new();
    }

    // Tên hành động tiếng Việt cho các mã ở BR-SYS-01
    public static class ActivityLabels
    {
        private static readonly Dictionary<string, string> ActionNames = new()
        {
            [ActivityActions.Login] = "Đăng nhập",
            [ActivityActions.LoginFailed] = "Đăng nhập thất bại",
            [ActivityActions.Logout] = "Đăng xuất",
            [ActivityActions.PasswordChanged] = "Đổi mật khẩu",
            [ActivityActions.PasswordReset] = "Đặt lại mật khẩu",
            [ActivityActions.UserCreated] = "Tạo tài khoản",
            [ActivityActions.UserUpdated] = "Sửa tài khoản",
            [ActivityActions.UserDeactivated] = "Vô hiệu hóa tài khoản",
            [ActivityActions.UserActivated] = "Kích hoạt tài khoản",
            [ActivityActions.RoleChanged] = "Đổi vai trò",
            [ActivityActions.UserAnonymized] = "Ẩn danh hóa tài khoản",
            [ActivityActions.DepartmentCreated] = "Tạo phòng ban",
            [ActivityActions.DepartmentUpdated] = "Sửa phòng ban",
            [ActivityActions.DepartmentDeleted] = "Xóa phòng ban",
            [ActivityActions.RoomCreated] = "Tạo phòng họp",
            [ActivityActions.RoomUpdated] = "Sửa phòng họp",
            [ActivityActions.RoomDeactivated] = "Ngừng hoạt động phòng họp",
            [ActivityActions.RoomDeleted] = "Xóa phòng họp",
            [ActivityActions.EquipmentCreated] = "Thêm thiết bị",
            [ActivityActions.EquipmentUpdated] = "Sửa thiết bị",
            [ActivityActions.EquipmentDeactivated] = "Ngừng dùng thiết bị",
            [ActivityActions.MeetingCreated] = "Tạo cuộc họp",
            [ActivityActions.MeetingPublished] = "Gửi lời mời họp",
            [ActivityActions.MeetingUpdated] = "Sửa cuộc họp",
            [ActivityActions.MeetingStarted] = "Bắt đầu cuộc họp",
            [ActivityActions.MeetingClosed] = "Kết thúc cuộc họp",
            [ActivityActions.MeetingReopened] = "Mở lại cuộc họp",
            [ActivityActions.MeetingCancelled] = "Hủy cuộc họp",
            [ActivityActions.MeetingDraftDeleted] = "Xóa cuộc họp nháp",
            [ActivityActions.ProjectCreated] = "Tạo dự án",
            [ActivityActions.ProjectStatusChanged] = "Đổi trạng thái dự án",
            [ActivityActions.ProjectArchived] = "Lưu trữ dự án",
            [ActivityActions.ProjectUnarchived] = "Bỏ lưu trữ dự án",
            [ActivityActions.TaskDeleted] = "Xóa công việc",
            [ActivityActions.TasksTransferred] = "Chuyển giao công việc",
            [ActivityActions.MeetingsTransferred] = "Chuyển giao cuộc họp",
            [ActivityActions.LabelCreated] = "Tạo nhãn",
            [ActivityActions.LabelUpdated] = "Sửa nhãn",
            [ActivityActions.LabelDeleted] = "Xóa nhãn",
            [ActivityActions.SettingsUpdated] = "Sửa cấu hình hệ thống",
            [ActivityActions.AdminOverride] = "Admin thao tác ngoài vai trò"
        };

        public static string Action(string action) => ActionNames.GetValueOrDefault(action, action);

        // Tên loại đối tượng trong bản ghi nhật ký
        public static string Entity(string? entityType) => entityType switch
        {
            "Project" => "Dự án",
            "Meeting" => "Cuộc họp",
            "Task" => "Công việc",
            "User" => "Người dùng",
            "Room" => "Phòng họp",
            "Department" => "Phòng ban",
            "Equipment" => "Thiết bị",
            "Label" => "Nhãn",
            null => string.Empty,
            _ => entityType
        };
    }
}
