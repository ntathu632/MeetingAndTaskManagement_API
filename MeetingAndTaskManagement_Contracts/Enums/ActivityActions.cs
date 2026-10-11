namespace MeetingAndTaskManagement_Contracts.Enums
{
    // BR-SYS-01: danh mục hành động ghi vào nhật ký hoạt động; lưu dạng chuỗi (SRS 7.3 bảng 31)
    public static class ActivityActions
    {
        public const string Login = "LOGIN";
        public const string LoginFailed = "LOGIN_FAILED";
        public const string Logout = "LOGOUT";
        public const string PasswordChanged = "PASSWORD_CHANGED";
        public const string PasswordReset = "PASSWORD_RESET";
        public const string UserCreated = "USER_CREATED";
        public const string UserUpdated = "USER_UPDATED";
        public const string UserDeactivated = "USER_DEACTIVATED";
        public const string UserActivated = "USER_ACTIVATED";
        public const string RoleChanged = "ROLE_CHANGED";
        public const string UserAnonymized = "USER_ANONYMIZED";
        public const string DepartmentCreated = "DEPARTMENT_CREATED";
        public const string DepartmentUpdated = "DEPARTMENT_UPDATED";
        public const string DepartmentDeleted = "DEPARTMENT_DELETED";
        public const string RoomCreated = "ROOM_CREATED";
        public const string RoomUpdated = "ROOM_UPDATED";
        public const string RoomDeactivated = "ROOM_DEACTIVATED";
        public const string RoomDeleted = "ROOM_DELETED";
        public const string EquipmentCreated = "EQUIPMENT_CREATED";
        public const string EquipmentUpdated = "EQUIPMENT_UPDATED";
        public const string EquipmentDeactivated = "EQUIPMENT_DEACTIVATED";
        public const string MeetingCreated = "MEETING_CREATED";
        public const string MeetingPublished = "MEETING_PUBLISHED";
        public const string MeetingUpdated = "MEETING_UPDATED";
        public const string MeetingStarted = "MEETING_STARTED";
        public const string MeetingClosed = "MEETING_CLOSED";
        public const string MeetingReopened = "MEETING_REOPENED";
        public const string MeetingCancelled = "MEETING_CANCELLED";
        public const string MeetingDraftDeleted = "MEETING_DRAFT_DELETED";
        public const string ProjectCreated = "PROJECT_CREATED";
        public const string ProjectStatusChanged = "PROJECT_STATUS_CHANGED";
        public const string ProjectArchived = "PROJECT_ARCHIVED";
        public const string ProjectUnarchived = "PROJECT_UNARCHIVED";
        public const string TaskDeleted = "TASK_DELETED";
        public const string TasksTransferred = "TASKS_TRANSFERRED";
        public const string MeetingsTransferred = "MEETINGS_TRANSFERRED";
        public const string LabelCreated = "LABEL_CREATED";
        public const string LabelUpdated = "LABEL_UPDATED";
        public const string LabelDeleted = "LABEL_DELETED";
        public const string SettingsUpdated = "SETTINGS_UPDATED";
        public const string AdminOverride = "ADMIN_OVERRIDE";

        public static IReadOnlyList<string> All { get; } = new[]
        {
            Login, LoginFailed, Logout, PasswordChanged, PasswordReset,
            UserCreated, UserUpdated, UserDeactivated, UserActivated, RoleChanged, UserAnonymized,
            DepartmentCreated, DepartmentUpdated, DepartmentDeleted,
            RoomCreated, RoomUpdated, RoomDeactivated, RoomDeleted,
            EquipmentCreated, EquipmentUpdated, EquipmentDeactivated,
            MeetingCreated, MeetingPublished, MeetingUpdated, MeetingStarted, MeetingClosed, MeetingReopened, MeetingCancelled, MeetingDraftDeleted,
            ProjectCreated, ProjectStatusChanged, ProjectArchived, ProjectUnarchived,
            TaskDeleted, TasksTransferred, MeetingsTransferred,
            LabelCreated, LabelUpdated, LabelDeleted,
            SettingsUpdated, AdminOverride
        };
    }
}
