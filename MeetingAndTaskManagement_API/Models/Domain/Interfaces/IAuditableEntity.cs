namespace MeetingAndTaskManagement_API.Models.Domain.Interfaces
{
    // CreatedBy không khai báo ở đây vì AppUser cho phép NULL còn các bảng khác thì không (SRS 7.3 bảng 1)
    public interface IAuditableEntity
    {
        DateTime CreatedAt { get; set; }
        DateTime? UpdatedAt { get; set; }
        int? UpdatedBy { get; set; }
    }
}
