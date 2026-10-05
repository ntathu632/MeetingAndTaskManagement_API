namespace MeetingAndTaskManagement_API.Services.Auth
{
    // BR-AUTH-03: các claim không có sẵn trong JwtRegisteredClaimNames
    public static class AppClaimTypes
    {
        public const string Role = "role";
        public const string SecurityStamp = "stamp";
    }
}
