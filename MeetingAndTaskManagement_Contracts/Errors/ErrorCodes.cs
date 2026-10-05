namespace MeetingAndTaskManagement_Contracts.Errors
{
    // SRS 8.6
    public static class ErrorCodes
    {
        public const string ValidationError = "VALIDATION_ERROR";
        public const string WeakPassword = "WEAK_PASSWORD";
        public const string InvalidCurrentPassword = "INVALID_CURRENT_PASSWORD";
        public const string InvalidCredentials = "INVALID_CREDENTIALS";
        public const string InvalidRefreshToken = "INVALID_REFRESH_TOKEN";
        public const string SessionExpired = "SESSION_EXPIRED";
        public const string TokenRevoked = "TOKEN_REVOKED";
        public const string Unauthorized = "UNAUTHORIZED";
        public const string AccountDisabled = "ACCOUNT_DISABLED";
        public const string AccountLocked = "ACCOUNT_LOCKED";
        public const string PasswordChangeRequired = "PASSWORD_CHANGE_REQUIRED";
        public const string Forbidden = "FORBIDDEN";
        public const string InternalError = "INTERNAL_ERROR";
    }
}
