using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Exceptions
{
    // Mã HTTP và tiêu đề của từng mã lỗi theo SRS 8.6
    public static class ErrorDefinitions
    {
        private static readonly Dictionary<string, (int StatusCode, string Title)> Definitions = new()
        {
            [ErrorCodes.ValidationError] = (StatusCodes.Status400BadRequest, "Dữ liệu không hợp lệ"),
            [ErrorCodes.WeakPassword] = (StatusCodes.Status400BadRequest, "Mật khẩu không đạt yêu cầu"),
            [ErrorCodes.InvalidCurrentPassword] = (StatusCodes.Status400BadRequest, "Mật khẩu hiện tại không đúng"),
            [ErrorCodes.InvalidCredentials] = (StatusCodes.Status401Unauthorized, "Email hoặc mật khẩu không đúng"),
            [ErrorCodes.InvalidRefreshToken] = (StatusCodes.Status401Unauthorized, "Phiên đăng nhập không hợp lệ"),
            [ErrorCodes.InvalidResetToken] = (StatusCodes.Status400BadRequest, "Liên kết đặt lại mật khẩu không hợp lệ hoặc đã hết hạn"),
            [ErrorCodes.SessionExpired] = (StatusCodes.Status401Unauthorized, "Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại"),
            [ErrorCodes.TokenRevoked] = (StatusCodes.Status401Unauthorized, "Phiên đăng nhập không còn hiệu lực"),
            [ErrorCodes.Unauthorized] = (StatusCodes.Status401Unauthorized, "Bạn cần đăng nhập"),
            [ErrorCodes.AccountDisabled] = (StatusCodes.Status403Forbidden, "Tài khoản đã bị vô hiệu hóa"),
            [ErrorCodes.AccountLocked] = (StatusCodes.Status403Forbidden, "Tài khoản đang bị khóa tạm thời"),
            [ErrorCodes.PasswordChangeRequired] = (StatusCodes.Status403Forbidden, "Bạn cần đổi mật khẩu trước khi tiếp tục"),
            [ErrorCodes.Forbidden] = (StatusCodes.Status403Forbidden, "Bạn không có quyền thực hiện thao tác này"),
            [ErrorCodes.NotFound] = (StatusCodes.Status404NotFound, "Không tìm thấy dữ liệu"),
            [ErrorCodes.EmailExists] = (StatusCodes.Status409Conflict, "Email đã được sử dụng"),
            [ErrorCodes.FileTypeNotAllowed] = (StatusCodes.Status400BadRequest, "Định dạng tệp không được phép"),
            [ErrorCodes.FileTooLarge] = (StatusCodes.Status400BadRequest, "Tệp vượt quá dung lượng cho phép"),
            [ErrorCodes.TooManyFiles] = (StatusCodes.Status400BadRequest, "Đã đạt số tệp tối đa"),
            [ErrorCodes.AssigneeNotParticipant] = (StatusCodes.Status400BadRequest, "Người được giao phải là người tham dự cuộc họp"),
            [ErrorCodes.AssigneeNotProjectMember] = (StatusCodes.Status400BadRequest, "Người được giao phải là thành viên của dự án"),
            [ErrorCodes.LastAdmin] = (StatusCodes.Status409Conflict, "Hệ thống phải còn ít nhất một quản trị viên"),
            [ErrorCodes.UserNotDeactivated] = (StatusCodes.Status409Conflict, "Chỉ ẩn danh hóa được tài khoản đã vô hiệu"),
            [ErrorCodes.DepartmentRequired] = (StatusCodes.Status400BadRequest, "Người dùng phải thuộc một phòng ban"),
            [ErrorCodes.UserInactive] = (StatusCodes.Status400BadRequest, "Có người dùng đã bị vô hiệu hóa"),
            [ErrorCodes.InvalidParentDepartment] = (StatusCodes.Status400BadRequest, "Phòng ban cha không hợp lệ"),
            [ErrorCodes.DepartmentCodeExists] = (StatusCodes.Status409Conflict, "Mã phòng ban đã tồn tại"),
            [ErrorCodes.DepartmentNotEmpty] = (StatusCodes.Status409Conflict, "Phòng ban còn thành viên hoặc phòng ban con"),
            [ErrorCodes.EquipmentNameExists] = (StatusCodes.Status409Conflict, "Tên thiết bị đã tồn tại"),
            [ErrorCodes.RoomNameExists] = (StatusCodes.Status409Conflict, "Tên phòng họp đã tồn tại"),
            [ErrorCodes.RoomInactive] = (StatusCodes.Status400BadRequest, "Phòng họp đang ngừng hoạt động"),
            [ErrorCodes.RoomConflict] = (StatusCodes.Status409Conflict, "Phòng đã có lịch trong khung giờ này"),
            [ErrorCodes.RoomHasFutureMeetings] = (StatusCodes.Status409Conflict, "Phòng còn cuộc họp sắp diễn ra"),
            [ErrorCodes.RoomInUse] = (StatusCodes.Status409Conflict, "Phòng đã từng được sử dụng, chỉ có thể ngừng hoạt động"),
            [ErrorCodes.TooManyParticipants] = (StatusCodes.Status400BadRequest, "Vượt quá 500 người tham dự"),
            [ErrorCodes.MeetingNotEditable] = (StatusCodes.Status409Conflict, "Không thể thực hiện thao tác ở trạng thái hiện tại của cuộc họp"),
            [ErrorCodes.ConcurrencyConflict] = (StatusCodes.Status412PreconditionFailed, "Dữ liệu vừa được người khác cập nhật"),
            [ErrorCodes.RateLimited] = (StatusCodes.Status429TooManyRequests, "Bạn thao tác quá nhanh, vui lòng thử lại sau"),
            [ErrorCodes.LabelNameExists] = (StatusCodes.Status409Conflict, "Tên nhãn đã tồn tại"),
            [ErrorCodes.PreconditionRequired] = (StatusCodes.Status428PreconditionRequired, "Thiếu thông tin phiên bản dữ liệu"),
            [ErrorCodes.InvalidStatusTransition] = (StatusCodes.Status409Conflict, "Không thể chuyển sang trạng thái này"),
            [ErrorCodes.MeetingClosed] = (StatusCodes.Status409Conflict, "Cuộc họp không còn nhận phản hồi"),
            [ErrorCodes.CannotRemoveKeyParticipant] = (StatusCodes.Status409Conflict, "Không thể xóa người tổ chức, chủ trì hoặc thư ký khỏi cuộc họp"),
            [ErrorCodes.MeetingWarnings] = (StatusCodes.Status409Conflict, "Cuộc họp có cảnh báo cần xác nhận"),
            [ErrorCodes.MeetingTooEarly] = (StatusCodes.Status409Conflict, "Cuộc họp hiện chưa tới giờ. Chỉ được bắt đầu sớm nhất 15 phút trước giờ họp"),
            [ErrorCodes.HoldPending] = (StatusCodes.Status409Conflict, "Bạn đang giữ một phòng chưa hoàn tất cuộc họp. Hãy hoàn tất hoặc hủy lượt giữ đó trước khi đặt phòng khác"),
            [ErrorCodes.RoomHoldExpired] = (StatusCodes.Status409Conflict, "Đã hết thời gian giữ phòng, phòng đã được nhả. Hãy đặt lại phòng"),
            [ErrorCodes.ParticipantBusy] = (StatusCodes.Status409Conflict, "Có người tham dự đang bận ở một cuộc họp khác cùng thời gian"),
            [ErrorCodes.ProjectArchived] = (StatusCodes.Status409Conflict, "Dự án đã lưu trữ"),
            [ErrorCodes.LastProjectLead] = (StatusCodes.Status409Conflict, "Dự án phải có ít nhất một trưởng dự án"),
            [ErrorCodes.MemberHasOpenTasks] = (StatusCodes.Status409Conflict, "Thành viên còn công việc chưa hoàn thành trong dự án"),
            [ErrorCodes.AssigneeOutOfScope] = (StatusCodes.Status403Forbidden, "Bạn không thể giao việc cho người này"),
            [ErrorCodes.TaskClosed] = (StatusCodes.Status409Conflict, "Công việc đã hoàn thành hoặc đã hủy"),
            [ErrorCodes.TaskNotDeletable] = (StatusCodes.Status409Conflict, "Chỉ xóa được công việc Cần làm hoặc Đã hủy"),
            [ErrorCodes.InternalError] = (StatusCodes.Status500InternalServerError, "Đã có lỗi xảy ra, vui lòng thử lại")
        };

        public static (int StatusCode, string Title) Get(string code)
        {
            return Definitions.TryGetValue(code, out var definition)
                ? definition
                : throw new ArgumentException($"Mã lỗi chưa được khai báo: {code}", nameof(code));
        }
    }
}
