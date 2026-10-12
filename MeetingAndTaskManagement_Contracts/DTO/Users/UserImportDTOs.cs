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

    public static class UserImportLimits
    {
        public const long MaxFileBytes = 10L * 1024 * 1024;
        public const int MaxRows = 500;
    }
}
