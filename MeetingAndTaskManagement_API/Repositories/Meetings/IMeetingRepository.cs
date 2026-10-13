using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Repositories.Meetings
{
    public enum MeetingSortField
    {
        StartTime,
        Title
    }

    // From/To là thời điểm UTC: From gồm, To không gồm (service đã đổi từ ngày sang thời điểm)
    public record MeetingSearchCriteria(
        int UserId,
        MeetingListScope Scope,
        DateTime? From,
        DateTime? To,
        MeetingStatus? Status,
        string? Keyword,
        MeetingSortField SortBy,
        bool Descending,
        int Page,
        int PageSize,
        // Chỉ cuộc họp thuộc dự án này, kèm cuộc họp mà thành viên dự án xem được (không phải Nháp, không Riêng tư)
        int? ProjectId = null,
        bool IsRoomBooking = false);

    // Một dòng danh sách: các cột cần hiển thị, đã nối sẵn phòng, người tổ chức, số người tham dự và phản hồi của người đang xem
    public record MeetingListRow(
        int Id,
        string Title,
        DateTime StartTime,
        DateTime EndTime,
        MeetingType Type,
        int? RoomId,
        string? RoomName,
        MeetingStatus Status,
        bool IsPrivate,
        int? SeriesId,
        AppUser Organizer,
        int ParticipantCount,
        ParticipantResponse? MyResponse,
        bool IsRoomBooking = false,
        int? ExpectedAttendees = null);

    // Bản ghi đã bị người khác sửa giữa lúc đọc và lúc lưu (RowVersion không khớp)
    public class ConcurrencyConflictException : Exception
    {
    }

    // Người đang có cuộc họp khác giao nhau về thời gian (BR-MTG-04a); ConflictStart/End là của cuộc họp bắt đầu sớm nhất trong số đó
    public record BusyParticipant(int UserId, DateTime ConflictStart, DateTime ConflictEnd);

    public interface IMeetingRepository
    {
        // FR-MTG-10: chỉ trả cuộc họp người dùng xem được theo phạm vi
        Task<(List<MeetingListRow> Items, int TotalItems)> SearchAsync(MeetingSearchCriteria criteria);
        // Kèm phòng, người tổ chức/chủ trì/thư ký, người tham dự (và người dùng), agenda (và người trình bày)
        Task<Meeting?> GetByIdAsync(int id);
        // Có theo dõi thay đổi, kèm người tham dự; dùng khi sửa
        Task<Meeting?> GetTrackedByIdAsync(int id);
        // Phòng kèm thiết bị, không theo dõi thay đổi.
        Task<Room?> GetRoomAsync(int roomId);
        // BR-MTG-19
        Task<Project?> GetProjectAsync(int projectId);
        // Người này có phải thành viên của dự án không.
        Task<bool> IsProjectMemberAsync(int projectId, int userId);
        // Lấy nhiều người dùng theo danh sách id.
        Task<List<AppUser>> GetUsersByIdsAsync(IReadOnlyCollection<int> ids);
        // Trong danh sách id gửi lên, những id nào thật sự là phòng ban (để báo lỗi id sai).
        Task<List<int>> GetExistingDepartmentIdsAsync(IReadOnlyCollection<int> ids);
        // BR-MTG-08: thành viên đang hoạt động trực tiếp của các phòng ban
        Task<List<int>> GetActiveDepartmentMemberIdsAsync(IReadOnlyCollection<int> departmentIds);
        // BR-MTG-02: có cuộc họp khác giữ phòng trong khoảng thời gian này không
        // excludeMeetingId: bỏ qua chính cuộc họp đang sửa
        Task<bool> HasRoomConflictAsync(int roomId, DateTime start, DateTime end, int? excludeMeetingId = null);
        // Như trên nhưng bỏ qua nhiều cuộc họp cùng lúc (các buổi của chuỗi đang được sửa cùng nhau)
        Task<bool> HasRoomConflictAsync(int roomId, DateTime start, DateTime end, IReadOnlyCollection<int> excludeMeetingIds);
        // BR-MTG-13: mọi buổi của chuỗi, có theo dõi thay đổi, kèm người tham dự và agenda, theo thứ tự thời gian
        Task<List<Meeting>> GetTrackedSeriesMeetingsAsync(int seriesId);
        // Lịch đã Accepted dùng để chặn tham gia trùng giờ; includePending chỉ dùng để cảnh báo lời mời.
        Task<List<BusyParticipant>> FindBusyParticipantsAsync(IReadOnlyCollection<int> userIds, DateTime start, DateTime end, int? excludeMeetingId, bool includePending = false);
        // FR-ROOM-04: phòng đang hoạt động, không trùng lịch, sức chứa đủ, sắp xếp theo sức chứa tăng dần
        Task<List<Room>> FindAvailableRoomsAsync(DateTime start, DateTime end, int minCapacity, int limit);
        // Khóa lịch và phòng trong transaction, gồm cả xác nhận tham gia họp trực tuyến.
        Task<T> RunWithRoomLockAsync<T>(int? roomId, Func<Task<T>> action);
        // Lượt giữ phòng còn hạn của một người đặt (sắp hết hạn nhất), kèm phòng; null nếu không có (BR-MTG-22)
        Task<Meeting?> GetActiveHoldAsync(int organizerId, DateTime nowUtc);

        // BR-MTG-23: cuộc họp sắp tới giờ mà người dùng tham dự (không tính người đã từ chối) hoặc là người tổ chức, chủ trì, thư ký (cửa sổ 15 phút trước và sau giờ bắt đầu)
        Task<List<Meeting>> GetStartRemindersAsync(int userId, DateTime fromUtc, DateTime toUtc);

        // BR-MTG-23: cuộc họp Đã lên lịch đã quá giờ bắt đầu mà chưa ai mở (kèm người tham dự), chỉ xét trong khoảng gần đây
        Task<List<Meeting>> GetNoShowMeetingsAsync(DateTime startedBeforeUtc, DateTime notBeforeUtc);
        // Cuộc họp đang họp mà đã quá giờ kết thúc, để worker tự kết thúc. Bỏ qua cuộc họp từng được mở lại vì người tổ chức cố ý họp tiếp.
        Task<List<Meeting>> GetOverdueInProgressMeetingsAsync(DateTime endedBeforeUtc);

        // Hủy các lượt giữ phòng quá hạn (BR-MTG-22) để nhả phòng; trả về số lượt đã hủy
        Task<int> ReleaseExpiredHoldsAsync(DateTime nowUtc);

        // Thêm cuộc họp mới (chưa ghi xuống CSDL cho tới khi gọi SaveChangesAsync).
        void Add(Meeting meeting);
        // Xóa hẳn cuộc họp Nháp cùng người tham dự và agenda (BR-MTG-14); các khóa ngoại không xóa dây chuyền nên phải xóa từng bảng con
        void Remove(Meeting meeting);
        void RemoveParticipant(MeetingParticipant participant);
        void RemoveAgendaItem(MeetingAgendaItem item);
        // Ghi mọi thay đổi đang chờ; ném ConcurrencyConflictException nếu RowVersion không khớp.
        Task SaveChangesAsync();
    }
}
