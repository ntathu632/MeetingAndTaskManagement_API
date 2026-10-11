using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Services.Auth;

namespace MeetingAndTaskManagement_API.Tests.Services
{
    public class PasswordPolicyValidatorTests
    {
        private static readonly AppUser User = new() { Email = "ndtthu@gmail.com", FullName = "Anh Thư" };

        private static async Task<IReadOnlyList<string>> ValidateAsync(string password)
        {
            var validator = new PasswordPolicyValidator(new EmptyCommonPasswordList());
            var result = await validator.ValidateAsync(null!, User, password);
            return result.Errors.Select(e => e.Code).ToList();
        }

        [Theory]
        [InlineData("MeetSpace2026Moi")]
        [InlineData("MEETSPACE-lichhop")]
        [InlineData("anhthu2026Moi")]
        [InlineData("NDTTHU-lichhop")]
        public async Task Rejects_PasswordsContainingTheSystemNameOrPersonalInfo(string password)
        {
            var errors = await ValidateAsync(password);

            Assert.Equal(new[] { "PasswordContainsPersonalInfo" }, errors);
        }

        [Fact]
        public async Task Accepts_AStrongPasswordWithoutPersonalInfo()
        {
            var errors = await ValidateAsync("Lichhopmoituan2026");

            Assert.Empty(errors);
        }

        [Fact]
        public async Task RejectsTooShortAndTooLong()
        {
            Assert.Equal(new[] { "PasswordTooShort" }, await ValidateAsync("Ab12345"));
            Assert.Equal(new[] { "PasswordTooLong" }, await ValidateAsync(new string('x', 65)));
        }

        private class EmptyCommonPasswordList : ICommonPasswordList
        {
            public bool Contains(string password) => false;
        }
    }
}
