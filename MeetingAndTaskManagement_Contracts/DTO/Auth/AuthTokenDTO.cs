namespace MeetingAndTaskManagement_Contracts.DTO.Auth
{
    // SRS 8.5: phản hồi của đăng nhập và refresh
    public class AuthTokenDTO
    {
        public string AccessToken { get; set; } = string.Empty;
        public DateTime AccessTokenExpiresAt { get; set; }
        public string RefreshToken { get; set; } = string.Empty;
        public DateTime RefreshTokenExpiresAt { get; set; }
        public DateTime SessionExpiresAt { get; set; }
        public bool MustChangePassword { get; set; }
    }
}
