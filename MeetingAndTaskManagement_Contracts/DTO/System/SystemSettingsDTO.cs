using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Contracts.DTO.System
{
    // GET và PUT /admin/settings (FR-SYS-02). Thông số SMTP không cấu hình ở đây (NFR-SEC-09)
    public class SystemSettingsDTO : IValidatableObject
    {
        public static readonly int[] ReminderChoices = { 5, 10, 15, 30, 60 };

        // Giờ bắt đầu và kết thúc ngày làm việc, dạng HH:mm (BR-RPT-02)
        [Required(ErrorMessage = "Vui lòng nhập giờ bắt đầu")]
        [RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$", ErrorMessage = "Giờ phải có dạng HH:mm")]
        public string WorkdayStart { get; set; } = "08:00";

        [Required(ErrorMessage = "Vui lòng nhập giờ kết thúc")]
        [RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$", ErrorMessage = "Giờ phải có dạng HH:mm")]
        public string WorkdayEnd { get; set; } = "17:00";

        // Ngày làm việc trong tuần: 1 = thứ Hai … 7 = Chủ nhật
        public List<int> WorkingDays { get; set; } = new() { 1, 2, 3, 4, 5 };

        // Thời gian nhắc họp mặc định cho tài khoản mới, ∈ {5, 10, 15, 30, 60} phút
        public int DefaultReminderMinutes { get; set; } = 15;

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (TimeOnly.TryParse(WorkdayStart, out var start) && TimeOnly.TryParse(WorkdayEnd, out var end) && end <= start)
            {
                yield return new ValidationResult("Giờ kết thúc phải sau giờ bắt đầu", new[] { nameof(WorkdayEnd) });
            }
            if (WorkingDays == null || WorkingDays.Count == 0)
            {
                yield return new ValidationResult("Phải chọn ít nhất một ngày làm việc", new[] { nameof(WorkingDays) });
            }
            else if (WorkingDays.Any(d => d < 1 || d > 7))
            {
                yield return new ValidationResult("Ngày làm việc phải từ 1 (thứ Hai) đến 7 (Chủ nhật)", new[] { nameof(WorkingDays) });
            }
            if (!ReminderChoices.Contains(DefaultReminderMinutes))
            {
                yield return new ValidationResult("Thời gian nhắc họp phải là 5, 10, 15, 30 hoặc 60 phút", new[] { nameof(DefaultReminderMinutes) });
            }
        }
    }
}
