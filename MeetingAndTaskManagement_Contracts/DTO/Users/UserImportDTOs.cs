namespace MeetingAndTaskManagement_Contracts.DTO.Users
{
    // POST /users/import (FR-USR-08): dòng hợp lệ được tạo như FR-USR-01, dòng lỗi trả kèm số dòng và lý do
    public class UserImportResultDTO
    {
        public int CreatedCount => Created.Count;
        public int FailedCount => Failed.Count;
        public List<UserImportCreatedDTO> Created { get; set; } = new();
        public List<UserImportErrorDTO> Failed { get; set; } = new();
    }

    public class UserImportCreatedDTO
    {
        // Số dòng trong file Excel (dòng 1 là tiêu đề)
        public int Row { get; set; }
        public int UserId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        // Chỉ Admin thấy; cần chuyển cho người dùng khi EmailSent = false
        public string TemporaryPassword { get; set; } = string.Empty;
        public bool EmailSent { get; set; }
    }

    public class UserImportErrorDTO
    {
        public int Row { get; set; }
        public string? Email { get; set; }
        public string Reason { get; set; } = string.Empty;
    }

    // POST /users/import/preview (FR-USR-08): đọc và kiểm tra tệp nhưng chưa tạo tài khoản nào
    public class UserImportPreviewDTO
    {
        public int ValidCount => Rows.Count(r => r.Error == null);
        public int InvalidCount => Rows.Count(r => r.Error != null);
        public List<UserImportPreviewRowDTO> Rows { get; set; } = new();
    }

    public class UserImportPreviewRowDTO
    {
        // Số dòng trong file Excel (dòng 1 là tiêu đề)
        public int Row { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? PhoneNumber { get; set; }
        public string? Position { get; set; }
        public string? DepartmentCode { get; set; }
        public string? DepartmentName { get; set; }
        public string Role { get; set; } = string.Empty;
        // Null khi dòng hợp lệ
        public string? Error { get; set; }
    }

    public static class UserImportLimits
    {
        public const long MaxFileBytes = 10L * 1024 * 1024;
        public const int MaxRows = 500;
    }
}
