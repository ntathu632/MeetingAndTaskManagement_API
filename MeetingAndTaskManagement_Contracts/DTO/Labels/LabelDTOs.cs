using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Contracts.DTO.Labels
{
    public class LabelDTO
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        // Dạng #RRGGBB
        public string Color { get; set; } = string.Empty;
    }

    // POST /labels và PUT /labels/{id} (FR-TSK-15). BR-GEN-04: tên 2–100 ký tự sau khi bỏ khoảng trắng hai đầu
    public class SaveLabelRequestDTO
    {
        private string _name = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập tên nhãn")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Tên nhãn dài 2–100 ký tự")]
        public string Name
        {
            get => _name;
            set => _name = value?.Trim() ?? string.Empty;
        }

        [Required(ErrorMessage = "Vui lòng chọn màu")]
        [RegularExpression("^#[0-9A-Fa-f]{6}$", ErrorMessage = "Màu phải có dạng #RRGGBB")]
        public string Color { get; set; } = string.Empty;
    }

    // PUT /tasks/{id}/labels: thay toàn bộ nhãn của công việc
    public class SetTaskLabelsRequestDTO
    {
        public List<int> LabelIds { get; set; } = new();
    }
}
