using System.ComponentModel.DataAnnotations;
using System.Text;

namespace MeetingAndTaskManagement_API.Options
{
    public class JwtOptions : IValidatableObject
    {
        public const string SectionName = "Jwt";

        // NFR-SEC-09: khóa ký tối thiểu 32 byte
        private const int MinKeyBytes = 32;

        [Required]
        public string Issuer { get; set; } = string.Empty;

        [Required]
        public string Audience { get; set; } = string.Empty;

        [Required]
        public string Key { get; set; } = string.Empty;

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (Encoding.UTF8.GetByteCount(Key) < MinKeyBytes)
            {
                yield return new ValidationResult(
                    $"Jwt:Key phải dài tối thiểu {MinKeyBytes} byte, đặt bằng User Secrets",
                    new[] { nameof(Key) });
            }
        }
    }
}
