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
        public const string InvalidResetToken = "INVALID_RESET_TOKEN";
        public const string SessionExpired = "SESSION_EXPIRED";
        public const string TokenRevoked = "TOKEN_REVOKED";
        public const string Unauthorized = "UNAUTHORIZED";
        public const string AccountDisabled = "ACCOUNT_DISABLED";
        public const string AccountLocked = "ACCOUNT_LOCKED";
        public const string PasswordChangeRequired = "PASSWORD_CHANGE_REQUIRED";
        public const string Forbidden = "FORBIDDEN";
        public const string NotFound = "NOT_FOUND";
        public const string EmailExists = "EMAIL_EXISTS";
        public const string FileTypeNotAllowed = "FILE_TYPE_NOT_ALLOWED";
        public const string FileTooLarge = "FILE_TOO_LARGE";
        public const string TooManyFiles = "TOO_MANY_FILES";
        public const string AssigneeNotParticipant = "ASSIGNEE_NOT_PARTICIPANT";
        public const string AssigneeNotProjectMember = "ASSIGNEE_NOT_PROJECT_MEMBER";
        public const string LastAdmin = "LAST_ADMIN";
        public const string UserNotDeactivated = "USER_NOT_DEACTIVATED";
        public const string DepartmentRequired = "DEPARTMENT_REQUIRED";
        public const string UserInactive = "USER_INACTIVE";
        public const string InvalidParentDepartment = "INVALID_PARENT_DEPARTMENT";
        public const string DepartmentCodeExists = "DEPARTMENT_CODE_EXISTS";
        public const string DepartmentNotEmpty = "DEPARTMENT_NOT_EMPTY";
        public const string EquipmentNameExists = "EQUIPMENT_NAME_EXISTS";
        public const string RoomNameExists = "ROOM_NAME_EXISTS";
        public const string RoomInactive = "ROOM_INACTIVE";
        public const string RoomConflict = "ROOM_CONFLICT";
        public const string RoomHasFutureMeetings = "ROOM_HAS_FUTURE_MEETINGS";
        public const string RoomInUse = "ROOM_IN_USE";
        public const string TooManyParticipants = "TOO_MANY_PARTICIPANTS";
        public const string MeetingNotEditable = "MEETING_NOT_EDITABLE";
        public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
        public const string LabelNameExists = "LABEL_NAME_EXISTS";
        public const string RateLimited = "RATE_LIMITED";
        public const string PreconditionRequired = "PRECONDITION_REQUIRED";
        public const string InvalidStatusTransition = "INVALID_STATUS_TRANSITION";
        public const string MeetingClosed = "MEETING_CLOSED";
        public const string CannotRemoveKeyParticipant = "CANNOT_REMOVE_KEY_PARTICIPANT";
        public const string MeetingWarnings = "MEETING_WARNINGS";
        public const string ParticipantBusy = "PARTICIPANT_BUSY";
        public const string RoomHoldExpired = "ROOM_HOLD_EXPIRED";
        public const string HoldPending = "HOLD_PENDING";
        public const string MeetingTooEarly = "MEETING_TOO_EARLY";
        public const string ProjectArchived = "PROJECT_ARCHIVED";
        public const string LastProjectLead = "LAST_PROJECT_LEAD";
        public const string MemberHasOpenTasks = "MEMBER_HAS_OPEN_TASKS";
        public const string AssigneeOutOfScope = "ASSIGNEE_OUT_OF_SCOPE";
        public const string TaskClosed = "TASK_CLOSED";
        public const string TaskNotDeletable = "TASK_NOT_DELETABLE";
        public const string InternalError = "INTERNAL_ERROR";
    }
}
