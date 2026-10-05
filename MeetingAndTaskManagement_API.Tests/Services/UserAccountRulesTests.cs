using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Users;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Tests.Services
{
    public class UserAccountRulesTests
    {
        [Fact]
        public void TemporaryPassword_Has16CharsFromAlphabet_AndDiffersEachTime()
        {
            var passwords = Enumerable.Range(0, 50).Select(_ => TemporaryPasswordGenerator.Generate()).ToList();

            Assert.All(passwords, p =>
            {
                Assert.Equal(16, p.Length);
                Assert.All(p, c => Assert.Contains(c, TemporaryPasswordGenerator.Alphabet));
            });
            Assert.Equal(passwords.Count, passwords.Distinct().Count());
        }

        [Theory]
        [InlineData("Admin", "Admin")]
        [InlineData("manager", "Manager")]
        [InlineData("MEMBER", "Member")]
        public void RoleParser_NormalizesCase(string input, string expected)
        {
            Assert.Equal(expected, RoleParser.Parse(input));
        }

        [Theory]
        [InlineData("Boss")]
        [InlineData("")]
        [InlineData("7")]
        public void RoleParser_RejectsUnknownRoles(string input)
        {
            var exception = Assert.Throws<AppException>(() => RoleParser.Parse(input));

            Assert.Equal(ErrorCodes.ValidationError, exception.Code);
        }

        private static List<ValidationResult> Validate(object model)
        {
            var results = new List<ValidationResult>();
            Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
            return results;
        }

        private static SaveUserRequestDTO ValidRequest() => new()
        {
            FullName = "Nguyễn Văn A",
            Email = "a@congty.vn",
            PhoneNumber = "0912345678",
            Position = "Chuyên viên",
            DepartmentId = 1
        };

        [Fact]
        public void SaveUserRequest_ValidInput_PassesAndTrimsText()
        {
            var request = ValidRequest();
            request.FullName = "  Nguyễn Văn A  ";
            request.Email = " a@congty.vn ";
            request.Position = "   ";

            Assert.Empty(Validate(request));
            Assert.Equal("Nguyễn Văn A", request.FullName);
            Assert.Equal("a@congty.vn", request.Email);
            Assert.Null(request.Position);
        }

        [Theory]
        [InlineData("0912345678", true)]
        [InlineData("+84912345678", true)]
        [InlineData("091234567", true)]       // 9 chữ số
        [InlineData("09123456", false)]       // 8 chữ số
        [InlineData("0912345678901234", false)] // 16 chữ số
        [InlineData("09123abc78", false)]
        [InlineData("+", false)]
        public void SaveUserRequest_PhoneNumberRule(string phone, bool valid)
        {
            var request = ValidRequest();
            request.PhoneNumber = phone;

            Assert.Equal(valid, Validate(request).Count == 0);
        }

        [Theory]
        [InlineData("A", false)]                 // 1 ký tự
        [InlineData(" A ", false)]               // chỉ 1 ký tự sau khi cắt khoảng trắng
        [InlineData("An", true)]
        public void SaveUserRequest_FullNameLengthIsMeasuredAfterTrim(string fullName, bool valid)
        {
            var request = ValidRequest();
            request.FullName = fullName;

            Assert.Equal(valid, Validate(request).Count == 0);
        }

        [Theory]
        [InlineData("khong-phai-email")]
        [InlineData("")]
        public void SaveUserRequest_RejectsBadEmail(string email)
        {
            var request = ValidRequest();
            request.Email = email;

            Assert.NotEmpty(Validate(request));
        }

        [Fact]
        public void CreateUserRequest_RequiresRole()
        {
            var request = new CreateUserRequestDTO { FullName = "Nguyễn Văn A", Email = "a@congty.vn", DepartmentId = 1 };

            Assert.Contains(Validate(request), r => r.MemberNames.Contains(nameof(CreateUserRequestDTO.Role)));
        }
    }
}
