using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Contracts.DTO.Auth
{
    public class RefreshTokenRequestDTO
    {
        [Required(ErrorMessage = "Thiếu refresh token")]
        public string RefreshToken { get; set; } = string.Empty;
    }
}
