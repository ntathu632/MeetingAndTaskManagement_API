namespace MeetingAndTaskManagement_Web.Models.Meetings
{
    // SRS A1: mọi người dùng ở múi giờ UTC+7. API lưu và trả giờ UTC, giao diện đổi sang giờ Việt Nam để hiển thị
    // (cố định UTC+7, không phụ thuộc múi giờ của máy chủ)
    public static class VietnamTime
    {
        private static readonly TimeSpan Offset = TimeSpan.FromHours(7);

        public static DateTime FromUtc(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).Add(Offset);

        public static string Date(DateTime utc) => FromUtc(utc).ToString("dd/MM/yyyy");

        public static string Time(DateTime utc) => FromUtc(utc).ToString("HH:mm");

        // "20/10/2026 09:00 – 10:00", hoặc có cả hai ngày khi cuộc họp qua nửa đêm
        public static string Range(DateTime startUtc, DateTime endUtc)
        {
            var start = FromUtc(startUtc);
            var end = FromUtc(endUtc);
            return start.Date == end.Date
                ? $"{start:dd/MM/yyyy HH:mm} – {end:HH:mm}"
                : $"{start:dd/MM/yyyy HH:mm} – {end:dd/MM/yyyy HH:mm}";
        }
    }
}
