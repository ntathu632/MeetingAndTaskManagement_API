using MeetingAndTaskManagement_API.Options;
using MeetingAndTaskManagement_API.Services.Email;

namespace MeetingAndTaskManagement_API.Tests.Services
{
    public class AccountEmailTemplatesTests
    {
        [Fact]
        public void TemporaryPassword_ContainsLoginEmailAndPassword()
        {
            var (subject, body) = AccountEmailTemplates.TemporaryPassword("Nguyễn Văn A", "a@congty.vn", "AMe4BxpHUFyq9kTK");

            Assert.False(string.IsNullOrWhiteSpace(subject));
            Assert.Contains("a@congty.vn", body);
            Assert.Contains("AMe4BxpHUFyq9kTK", body);
        }

        [Fact]
        public void TemporaryPassword_HtmlEncodesUserSuppliedText()
        {
            var (_, body) = AccountEmailTemplates.TemporaryPassword("<script>alert(1)</script>", "a@congty.vn", "x");

            Assert.DoesNotContain("<script>", body);
            Assert.Contains("&lt;script&gt;", body);
        }

        [Theory]
        [InlineData("", "", false)]
        [InlineData("a@gmail.com", "", false)]
        [InlineData("", "secret", false)]
        [InlineData("a@gmail.com", "secret", true)]
        public void SmtpOptions_IsConfiguredOnlyWithUsernameAndPassword(string username, string password, bool expected)
        {
            var options = new SmtpOptions { Username = username, AppPassword = password };

            Assert.Equal(expected, options.IsConfigured);
        }
    }
}
