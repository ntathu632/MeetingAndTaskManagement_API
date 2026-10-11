using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Meetings;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Tests.Services
{
    public class MeetingRecurrenceTests
    {
        // Giờ Việt Nam -> UTC
        private static DateTime Vn(int month, int day, int hour, int minute = 0) =>
            DateTime.SpecifyKind(new DateTime(2026, month, day, hour, minute, 0).AddHours(-7), DateTimeKind.Utc);

        private static List<DateTime> Expand(string rule, DateTime start) =>
            MeetingRecurrence.Expand(MeetingRecurrence.Normalize(rule), start);

        [Fact]
        public void Weekly_EveryMonday_CountsTheRequestedNumberOfSessions()
        {
            var starts = Expand("FREQ=WEEKLY;INTERVAL=1;BYDAY=MO;COUNT=4", Vn(10, 12, 8, 30));

            Assert.Equal(new[] { Vn(10, 12, 8, 30), Vn(10, 19, 8, 30), Vn(10, 26, 8, 30), Vn(11, 2, 8, 30) }, starts);
        }

        [Fact]
        public void Weekly_UsesVietnamWeekdays_EvenWhenTheUtcDateIsTheDayBefore()
        {
            // 06:00 thứ Hai giờ Việt Nam là 23:00 Chủ nhật UTC; vẫn phải lặp vào thứ Hai và thứ Tư ở Việt Nam
            var starts = Expand("FREQ=WEEKLY;BYDAY=MO,WE;COUNT=4", Vn(10, 12, 6));

            Assert.Equal(new[] { Vn(10, 12, 6), Vn(10, 14, 6), Vn(10, 19, 6), Vn(10, 21, 6) }, starts);
        }

        [Fact]
        public void EveryWorkday_IsMondayToFriday()
        {
            var starts = Expand("FREQ=WEEKLY;BYDAY=MO,TU,WE,TH,FR;COUNT=6", Vn(10, 9, 9));

            Assert.Equal(new[] { Vn(10, 9, 9), Vn(10, 12, 9), Vn(10, 13, 9), Vn(10, 14, 9), Vn(10, 15, 9), Vn(10, 16, 9) }, starts);
        }

        [Fact]
        public void EveryNDays_AndEveryNWeeks()
        {
            Assert.Equal(new[] { Vn(10, 12, 9), Vn(10, 15, 9), Vn(10, 18, 9) }, Expand("FREQ=DAILY;INTERVAL=3;COUNT=3", Vn(10, 12, 9)));
            Assert.Equal(new[] { Vn(10, 12, 9), Vn(10, 26, 9) }, Expand("FREQ=WEEKLY;INTERVAL=2;BYDAY=MO;COUNT=2", Vn(10, 12, 9)));
        }

        [Fact]
        public void Monthly_ByDay_SkipsMonthsWithoutThatDay_WithoutCountingThem()
        {
            var starts = Expand("FREQ=MONTHLY;BYMONTHDAY=31;COUNT=3", Vn(1, 31, 9));

            Assert.Equal(new[] { Vn(1, 31, 9), Vn(3, 31, 9), Vn(5, 31, 9) }, starts);
        }

        [Fact]
        public void Monthly_ByWeekdayPosition_FirstSecondAndLast()
        {
            Assert.Equal(new[] { Vn(10, 5, 9), Vn(11, 2, 9), Vn(12, 7, 9) }, Expand("FREQ=MONTHLY;BYDAY=1MO;COUNT=3", Vn(10, 5, 9)));
            Assert.Equal(new[] { Vn(10, 30, 9), Vn(11, 27, 9) }, Expand("FREQ=MONTHLY;BYDAY=-1FR;COUNT=2", Vn(10, 30, 9)));
        }

        [Fact]
        public void Until_IncludesTheWholeLastDay_InVietnamTime()
        {
            var starts = Expand("FREQ=WEEKLY;BYDAY=MO;UNTIL=20261026", Vn(10, 12, 20));

            Assert.Equal(new[] { Vn(10, 12, 20), Vn(10, 19, 20), Vn(10, 26, 20) }, starts);
        }

        [Fact]
        public void Normalize_ProducesACanonicalForm_AndAcceptsAnRRulePrefix()
        {
            Assert.Equal("FREQ=WEEKLY;BYDAY=MO,WE;COUNT=10", MeetingRecurrence.Normalize(" rrule:freq=weekly;interval=1;byday=mo,we;count=10 "));
            Assert.Equal("FREQ=DAILY;INTERVAL=2;UNTIL=20261231T235959", MeetingRecurrence.Normalize("FREQ=DAILY;INTERVAL=2;UNTIL=20261231"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("NOT A RULE")]
        [InlineData("FREQ=HOURLY;COUNT=3")]
        [InlineData("FREQ=YEARLY;COUNT=3")]
        [InlineData("FREQ=DAILY")]
        [InlineData("FREQ=DAILY;COUNT=3;UNTIL=20261231")]
        [InlineData("FREQ=DAILY;INTERVAL=0;COUNT=3")]
        [InlineData("FREQ=DAILY;BYDAY=MO;COUNT=3")]
        [InlineData("FREQ=WEEKLY;BYDAY=XX;COUNT=3")]
        [InlineData("FREQ=WEEKLY;BYDAY=MO,MO;COUNT=3")]
        [InlineData("FREQ=WEEKLY;BYMONTHDAY=3;COUNT=3")]
        [InlineData("FREQ=MONTHLY;BYMONTHDAY=32;COUNT=3")]
        [InlineData("FREQ=MONTHLY;BYMONTHDAY=3;BYDAY=1MO;COUNT=3")]
        [InlineData("FREQ=MONTHLY;BYDAY=5MO;COUNT=3")]
        [InlineData("FREQ=DAILY;COUNT=0")]
        [InlineData("FREQ=DAILY;COUNT=201")]
        [InlineData("FREQ=DAILY;COUNT=3;BYSETPOS=1")]
        [InlineData("FREQ=DAILY;UNTIL=ngay-mai")]
        public void Normalize_RejectsRulesOutsideTheAllowedPatterns(string? rule)
        {
            var exception = Assert.Throws<AppException>(() => MeetingRecurrence.Normalize(rule));

            Assert.Equal(ErrorCodes.ValidationError, exception.Code);
        }

        [Fact]
        public void Expand_RejectsAStartThatDoesNotFallOnTheRule()
        {
            // 12/10/2026 là thứ Hai nhưng quy tắc chỉ lặp vào thứ Ba
            var exception = Assert.Throws<AppException>(() => Expand("FREQ=WEEKLY;BYDAY=TU;COUNT=3", Vn(10, 12, 9)));

            Assert.Equal(ErrorCodes.ValidationError, exception.Code);
        }

        [Fact]
        public void Expand_RejectsMoreThanTwoHundredSessions()
        {
            var exception = Assert.Throws<AppException>(() => Expand("FREQ=DAILY;UNTIL=20271231", Vn(10, 12, 9)));

            Assert.Equal(ErrorCodes.ValidationError, exception.Code);
        }
    }
}
