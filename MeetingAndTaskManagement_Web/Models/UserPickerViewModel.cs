namespace MeetingAndTaskManagement_Web.Models
{
    public record PickedItem(int Id, string FullName, bool IsRequired = false);

    // Dữ liệu cho partial _UserPicker: chọn người hoặc phòng ban, một hoặc nhiều
    public class UserPickerViewModel
    {
        // "users" hoặc "departments"
        public string Source { get; set; } = "users";
        // Tên trường ẩn gửi lên (ví dụ ChairId, Participants, DepartmentIds, userIds)
        public string Field { get; set; } = string.Empty;
        // Trường ẩn chứa tên hiển thị, để vẽ lại ô chọn khi form bị trả về do lỗi (chỉ khi chọn một)
        public string? NameField { get; set; }
        public bool Multiple { get; set; }
        public bool TableSelection { get; set; }
        // Mỗi người có ô "Bắt buộc"; khi đó Field là danh sách có chỉ số: Field[i].UserId, IsRequired, FullName
        public bool RequiredToggle { get; set; }
        public string Placeholder { get; set; } = "Gõ tên để tìm";
        public List<PickedItem> Selected { get; set; } = new();
    }
}
