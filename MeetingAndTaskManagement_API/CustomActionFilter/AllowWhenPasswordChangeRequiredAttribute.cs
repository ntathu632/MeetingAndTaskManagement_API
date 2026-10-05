namespace MeetingAndTaskManagement_API.CustomActionFilter
{
    // BR-AUTH-06: đánh dấu endpoint vẫn gọi được khi tài khoản đang bị buộc đổi mật khẩu
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
    public class AllowWhenPasswordChangeRequiredAttribute : Attribute
    {
    }
}
