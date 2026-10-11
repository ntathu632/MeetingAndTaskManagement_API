using System.Globalization;
using System.Text.RegularExpressions;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Meetings
{
    // BR-MTG-12: chuỗi họp lặp lại theo RRULE (RFC 5545). Quy tắc được tính theo giờ Việt Nam (BR-GEN-01) nên "thứ Hai" luôn là thứ Hai ở Việt Nam,
    // kể cả khi giờ họp sớm làm giờ UTC rơi sang ngày hôm trước
    public static class MeetingRecurrence
    {
        // Số buổi tối đa của một chuỗi (mỗi ngày trong cửa sổ 180 ngày của BR-MTG-01 là nhiều nhất)
        public const int MaxOccurrences = 200;

        private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
        private static readonly HashSet<string> AllowedKeys = new() { "FREQ", "INTERVAL", "BYDAY", "BYMONTHDAY", "COUNT", "UNTIL" };
        private static readonly HashSet<string> Weekdays = new() { "MO", "TU", "WE", "TH", "FR", "SA", "SU" };
        private static readonly Regex NthWeekday = new(@"^(1|2|3|4|-1)(MO|TU|WE|TH|FR|SA|SU)$", RegexOptions.Compiled);
        private static readonly Regex UntilFormat = new(@"^\d{8}(T\d{6}Z?)?$", RegexOptions.Compiled);

        // Kiểm tra quy tắc thuộc các mẫu cho phép và trả về dạng chuẩn hóa để lưu:
        // (a) mỗi N ngày; (b)(c) mỗi N tuần vào một hoặc nhiều thứ (mỗi ngày làm việc là BYDAY=MO,TU,WE,TH,FR);
        // (d) hằng tháng theo ngày; (e) hằng tháng theo thứ (thứ 1, 2, 3, 4 hoặc cuối cùng của tháng). Kết thúc theo UNTIL hoặc COUNT, không lặp vô hạn
        public static string Normalize(string? rule)
        {
            if (string.IsNullOrWhiteSpace(rule))
            {
                throw Invalid("Vui lòng nhập quy tắc lặp lại");
            }
            if (rule.Length > 500)
            {
                throw Invalid("Quy tắc lặp lại tối đa 500 ký tự");
            }

            var parts = new Dictionary<string, string>();
            foreach (var token in StripPrefix(rule.Trim()).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var pair = token.Split('=', 2);
                if (pair.Length != 2 || !AllowedKeys.Contains(pair[0].ToUpperInvariant()) || !parts.TryAdd(pair[0].ToUpperInvariant(), pair[1].ToUpperInvariant()))
                {
                    throw Invalid("Quy tắc lặp lại không hợp lệ hoặc không được hỗ trợ");
                }
            }

            if (!parts.TryGetValue("FREQ", out var frequency) || frequency is not ("DAILY" or "WEEKLY" or "MONTHLY"))
            {
                throw Invalid("Chỉ hỗ trợ lặp theo ngày, tuần hoặc tháng");
            }

            var interval = 1;
            if (parts.TryGetValue("INTERVAL", out var intervalText) && (!int.TryParse(intervalText, out interval) || interval < 1 || interval > 52))
            {
                throw Invalid("Khoảng lặp phải từ 1 đến 52");
            }

            var hasDays = parts.TryGetValue("BYDAY", out var byDay);
            var hasMonthDay = parts.TryGetValue("BYMONTHDAY", out var byMonthDay);
            switch (frequency)
            {
                case "DAILY":
                    if (hasDays || hasMonthDay)
                    {
                        throw Invalid("Lặp theo ngày không kèm thứ hoặc ngày trong tháng");
                    }
                    break;
                case "WEEKLY":
                    if (hasMonthDay || (hasDays && !byDay!.Split(',').All(Weekdays.Contains)))
                    {
                        throw Invalid("Lặp theo tuần chỉ chọn các thứ trong tuần (MO, TU, WE, TH, FR, SA, SU)");
                    }
                    if (hasDays && byDay!.Split(',').Distinct().Count() != byDay.Split(',').Length)
                    {
                        throw Invalid("Thứ trong tuần bị chọn trùng");
                    }
                    break;
                case "MONTHLY":
                    if (hasDays == hasMonthDay && hasDays)
                    {
                        throw Invalid("Lặp theo tháng chỉ chọn theo ngày hoặc theo thứ, không chọn cả hai");
                    }
                    if (hasMonthDay && (!int.TryParse(byMonthDay, out var day) || day < 1 || day > 31))
                    {
                        throw Invalid("Ngày trong tháng phải từ 1 đến 31");
                    }
                    if (hasDays && !NthWeekday.IsMatch(byDay!))
                    {
                        throw Invalid("Lặp theo thứ trong tháng dùng dạng thứ 1, 2, 3, 4 hoặc cuối cùng, ví dụ 2MO hoặc -1FR");
                    }
                    break;
            }

            var hasCount = parts.TryGetValue("COUNT", out var countText);
            var hasUntil = parts.TryGetValue("UNTIL", out var untilText);
            if (hasCount == hasUntil)
            {
                throw Invalid("Chuỗi lặp phải kết thúc theo ngày hoặc sau một số buổi (chọn một trong hai), không hỗ trợ lặp vô hạn");
            }
            if (hasCount && (!int.TryParse(countText, out var count) || count < 1 || count > MaxOccurrences))
            {
                throw Invalid($"Số buổi phải từ 1 đến {MaxOccurrences}");
            }
            if (hasUntil && !UntilFormat.IsMatch(untilText!))
            {
                throw Invalid("Ngày kết thúc chuỗi lặp không hợp lệ");
            }

            var normalized = new List<string> { $"FREQ={frequency}" };
            if (interval != 1)
            {
                normalized.Add($"INTERVAL={interval}");
            }
            if (hasDays)
            {
                normalized.Add($"BYDAY={byDay}");
            }
            if (hasMonthDay)
            {
                normalized.Add($"BYMONTHDAY={byMonthDay}");
            }
            normalized.Add(hasCount ? $"COUNT={countText}" : $"UNTIL={NormalizeUntil(untilText!)}");
            return string.Join(';', normalized);
        }

        // Các thời điểm bắt đầu (UTC) của mọi buổi, buổi đầu tiên là startUtc. Ném lỗi nếu buổi đầu tiên không rơi vào quy tắc
        // hoặc số buổi vượt MaxOccurrences
        public static List<DateTime> Expand(string normalizedRule, DateTime startUtc)
        {
            var startLocal = DateTime.SpecifyKind(startUtc + VietnamOffset, DateTimeKind.Unspecified);
            var calendarEvent = new CalendarEvent
            {
                Start = new CalDateTime(startLocal),
                End = new CalDateTime(startLocal.AddHours(1)),
                RecurrenceRule = new RecurrencePattern(normalizedRule)
            };

            var occurrences = calendarEvent.GetOccurrences(calendarEvent.Start)
                .Take(MaxOccurrences + 1)
                .Select(o => DateTime.SpecifyKind(o.Period.StartTime.Value - VietnamOffset, DateTimeKind.Utc))
                .ToList();

            if (occurrences.Count == 0 || occurrences[0] != startUtc)
            {
                throw Invalid("Buổi họp đầu tiên phải rơi vào quy tắc lặp lại (ví dụ lặp vào thứ Hai thì ngày bắt đầu phải là thứ Hai)");
            }
            if (occurrences.Count > MaxOccurrences)
            {
                throw Invalid($"Chuỗi lặp tối đa {MaxOccurrences} buổi");
            }
            return occurrences;
        }

        // UNTIL chỉ ngày thì tính đến hết ngày đó theo giờ Việt Nam; luôn lưu dạng không múi giờ (giờ Việt Nam) để khớp cách tính
        private static string NormalizeUntil(string until)
        {
            var text = until.TrimEnd('Z');
            if (text.Length == 8)
            {
                text += "T235959";
            }
            if (!DateTime.TryParseExact(text, "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            {
                throw Invalid("Ngày kết thúc chuỗi lặp không hợp lệ");
            }
            return text;
        }

        private static string StripPrefix(string rule) =>
            rule.StartsWith("RRULE:", StringComparison.OrdinalIgnoreCase) ? rule[6..] : rule;

        private static AppException Invalid(string message) => new(ErrorCodes.ValidationError, message);
    }
}
