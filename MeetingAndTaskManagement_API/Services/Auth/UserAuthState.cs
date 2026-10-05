namespace MeetingAndTaskManagement_API.Services.Auth
{
    public class UserAuthState
    {
        public string SecurityStamp { get; set; } = string.Empty;
        public bool MustChangePassword { get; set; }
    }
}
