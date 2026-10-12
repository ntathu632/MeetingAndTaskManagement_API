using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Web.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MeetingAndTaskManagement_Web.Areas.Admin.Models
{
    // Bộ lọc danh sách người dùng (GET /Admin/Users)
    public class UserFilterViewModel
    {
        public string? Keyword { get; set; }
        public int? DepartmentId { get; set; }
        public string? Role { get; set; }

        // "true" | "false" | rỗng = tất cả
        public string? Status { get; set; }
        // fullName | email | createdAt
        public string SortBy { get; set; } = "fullName";
        // asc | desc
        public string SortDir { get; set; } = "asc";
        public int Page { get; set; } = 1;
    }

    public class UserListViewModel
    {
        public UserFilterViewModel Filter { get; set; } = new();
        public List<UserDTO> Users { get; set; } = new();
        public PaginationViewModel Pagination { get; set; } = null!;
        public List<SelectListItem> DepartmentOptions { get; set; } = new();
        public List<SelectListItem> RoleOptions { get; set; } = new();
        // Tổng số kết quả khớp bộ lọc
        public int TotalItems { get; set; }
    }

    // SCR-23: form tạo / sửa tài khoản. Quy tắc kiểm tra giống API (BR-GEN-04); API vẫn kiểm tra lại
    public class UserFormViewModel
    {
        public int? Id { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập họ tên")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Họ tên dài 2–100 ký tự")]
        [Display(Name = "Họ tên")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập email")]
        [EmailAddress(ErrorMessage = "Email không hợp lệ")]
        [StringLength(256, ErrorMessage = "Email tối đa 256 ký tự")]
        [Display(Name = "Email")]
        public string Email { get; set; } = string.Empty;

        [RegularExpression(@"^\+?[0-9]{9,15}$", ErrorMessage = "Số điện thoại gồm 9–15 chữ số, có thể bắt đầu bằng +")]
        [Display(Name = "Số điện thoại")]
        public string? PhoneNumber { get; set; }

        [StringLength(100, ErrorMessage = "Chức danh tối đa 100 ký tự")]
        [Display(Name = "Chức danh")]
        public string? Position { get; set; }

        [Display(Name = "Phòng ban")]
        public int? DepartmentId { get; set; }

        // Chỉ dùng khi tạo mới; đổi vai trò của tài khoản có sẵn dùng thao tác riêng
        [Display(Name = "Vai trò")]
        public string? Role { get; set; }

        public bool IsCreate => Id == null;

        public List<SelectListItem> DepartmentOptions { get; set; } = new();
        public List<SelectListItem> RoleOptions { get; set; } = new();
    }

    // Trang hiển thị mật khẩu tạm đúng một lần (FR-USR-01, FR-USR-06)
    public class TemporaryPasswordViewModel
    {
        public string Heading { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string TemporaryPassword { get; set; } = string.Empty;
        public bool EmailSent { get; set; }
        public int UserId { get; set; }
    }

    // Trang xác nhận cho thao tác khó hoàn tác
    public class UserActionConfirmViewModel
    {
        public int UserId { get; set; }
        public string UserName { get; set; } = string.Empty;
        public string Heading { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string ButtonText { get; set; } = string.Empty;
        public string ButtonClass { get; set; } = "btn-danger";
        public string PostAction { get; set; } = string.Empty;
    }

    // Xác nhận đổi vai trò (SCR-23, FR-USR-04)
    public class UserRoleConfirmViewModel
    {
        public int UserId { get; set; }
        public string UserName { get; set; } = string.Empty;
        public string CurrentRole { get; set; } = string.Empty;
        public string NewRole { get; set; } = string.Empty;
    }

    // Import tài khoản từ Excel (SCR-23, FR-USR-08); Result có sau khi gửi tệp
    public class UserImportViewModel
    {
        // Bước 1: danh sách xem trước, tệp đang chờ xác nhận được giữ trong bộ nhớ máy chủ theo PreviewToken
        public UserImportPreviewDTO? Preview { get; set; }
        public string? PreviewToken { get; set; }
        public string? FileName { get; set; }
        // Bước 2: kết quả sau khi xác nhận
        public UserImportResultDTO? Result { get; set; }
    }

    // Chuyển giao công việc, cuộc họp, dự án trước khi vô hiệu hóa (SCR-23, FR-USR-07)
    public class UserTransferViewModel
    {
        public int UserId { get; set; }
        public string UserName { get; set; } = string.Empty;
        public UserOpenItemsDTO Items { get; set; } = new();
        public List<SelectListItem> Recipients { get; set; } = new();
        public TransferUserRequestDTO Form { get; set; } = new();
    }
}
