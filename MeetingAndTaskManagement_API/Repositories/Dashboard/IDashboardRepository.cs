namespace MeetingAndTaskManagement_API.Repositories.Dashboard
{
    public record DashboardRoomRow(int Id, string Name, int Capacity, string? Location, string? ImageFile, List<string> Equipment);

    public record RoomBookingRow(int RoomId, DateTime Start, DateTime End);

    public record MyMeetingRow(int Id, string Title, DateTime Start, DateTime End, string? RoomName, string? ProjectName, string? OrganizerDepartment);

    public interface IDashboardRepository
    {
        // Phòng đang hoạt động kèm tên thiết bị
        Task<List<DashboardRoomRow>> GetActiveRoomsAsync();

        // Thiết bị đang dùng (cho ô chọn thiết bị)
        Task<List<(int Id, string Name)>> GetActiveEquipmentAsync();

        // Cuộc họp đang giữ phòng (Scheduled, InProgress, Closed) giao với [fromUtc, toUtc)
        Task<List<RoomBookingRow>> GetRoomBookingsAsync(DateTime fromUtc, DateTime toUtc);

        // Cuộc họp người dùng tham dự (phản hồi khác Declined; Scheduled, InProgress, Closed) trong [fromUtc, toUtc), theo giờ bắt đầu
        Task<List<MyMeetingRow>> GetMyMeetingsAsync(int userId, DateTime fromUtc, DateTime toUtc);
    }
}
