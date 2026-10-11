namespace MeetingAndTaskManagement_Contracts.Enums
{
    // Thao tác người đang xem được phép làm với một cuộc họp (SRS 8.2 endpoint 42, 9.1): giao diện chỉ ẩn / hiện nút theo danh sách này
    public static class MeetingActions
    {
        public const string Edit = "Edit";
        public const string Publish = "Publish";
        public const string Start = "Start";
        public const string Close = "Close";
        public const string Reopen = "Reopen";
        public const string Cancel = "Cancel";
        public const string Delete = "Delete";
        public const string AddParticipants = "AddParticipants";
        public const string RemoveParticipants = "RemoveParticipants";
        public const string Respond = "Respond";
        public const string TakeAttendance = "TakeAttendance";
        public const string ManageAgenda = "ManageAgenda";
        public const string MarkAgendaDiscussed = "MarkAgendaDiscussed";
        public const string EditMinutes = "EditMinutes";
        public const string ManageTasks = "ManageTasks";
    }
}
