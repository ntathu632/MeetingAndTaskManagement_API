using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Models.Domain
{
    public class RefreshToken
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public Guid SessionId { get; set; }
        public string TokenHash { get; set; } = string.Empty;
        public bool IsPersistent { get; set; }
        public DateTime SessionExpiresAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? CreatedByIp { get; set; }
        public DateTime? RevokedAt { get; set; }
        public RefreshTokenRevokedReason? RevokedReason { get; set; }
        public string? ReplacedByTokenHash { get; set; }

        public AppUser? User { get; set; }
    }
}
