using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Users
{
    // Đổi tên vai trò người dùng gửi lên (không phân biệt hoa thường) về đúng tên trong AspNetRoles
    public static class RoleParser
    {
        public static string Parse(string role)
        {
            return Enum.TryParse<Role>(role, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)
                ? parsed.ToString()
                : throw new AppException(ErrorCodes.ValidationError, "role phải là Admin, Manager hoặc Member");
        }
    }
}
