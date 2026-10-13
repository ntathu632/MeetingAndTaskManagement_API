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
        // Vẫn gửi IsRequired nhưng không hiện ô tích "Bắt buộc" trên từng người
        public bool HideRequiredBox { get; set; }
        // Không vẽ nhãn người đã chọn ngay dưới ô nhập (danh sách được hiện ở nơi khác, ví dụ bảng người tham dự)
        public bool HideChips { get; set; }
        public string Placeholder { get; set; } = "Gõ tên để tìm";
        public List<PickedItem> Selected { get; set; } = new();
        // Field của một ô chọn khác trên cùng trang: ô này chỉ cho chọn trong số người đã chọn ở đó (thư ký chọn trong người tham dự)
        public string? RestrictTo { get; set; }
        // Tên hai ô giờ bắt đầu, kết thúc (giờ Việt Nam, ví dụ "StartLocal,EndLocal"): có thì kết quả tìm và người đã chọn báo ai đang bận
        public string? TimeInputs { get; set; }
        // Khung giờ cố định (UTC) cho trang đã biết sẵn giờ họp, ví dụ trang chi tiết cuộc họp
        public DateTime? StartUtc { get; set; }
        public DateTime? EndUtc { get; set; }
        // Bỏ qua chính cuộc họp này khi tính người bận
        public int? ExcludeMeetingId { get; set; }
    }
}
