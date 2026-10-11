using System.Globalization;
using System.Text;
using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.AspNetCore.Identity;

namespace MeetingAndTaskManagement_API.Services.Auth
{
    // BR-AUTH-01: nơi duy nhất kiểm tra mật khẩu; bộ kiểm tra mặc định của Identity đã được tắt trong Program.cs
    public class PasswordPolicyValidator : IPasswordValidator<AppUser>
    {
        public const int MinLength = 8;
        public const int MaxLength = 64;

        private const string SystemName = "meetspace";
        // Thông tin ngắn hơn mức này (sau khi chuẩn hóa) không kiểm tra để tránh chặn nhầm
        private const int MinPersonalInfoLength = 4;

        private readonly ICommonPasswordList _commonPasswordList;

        public PasswordPolicyValidator(ICommonPasswordList commonPasswordList)
        {
            _commonPasswordList = commonPasswordList;
        }

        public Task<IdentityResult> ValidateAsync(UserManager<AppUser> manager, AppUser user, string? password)
        {
            password ??= string.Empty;

            // NIST SP 800-63B: mỗi Unicode code point tính là một ký tự
            var length = password.EnumerateRunes().Count();

            if (length < MinLength)
            {
                return Fail("PasswordTooShort", $"Mật khẩu quá ngắn, tối thiểu {MinLength} ký tự");
            }
            if (length > MaxLength)
            {
                return Fail("PasswordTooLong", $"Mật khẩu quá dài, tối đa {MaxLength} ký tự");
            }
            if (_commonPasswordList.Contains(password))
            {
                return Fail("PasswordTooCommon", "Mật khẩu quá phổ biến hoặc đã bị lộ, vui lòng chọn mật khẩu khác");
            }
            if (ContainsPersonalInfo(user, password))
            {
                return Fail("PasswordContainsPersonalInfo", "Mật khẩu không được chứa email, họ tên của bạn hoặc chữ \"meetspace\"");
            }

            return Task.FromResult(IdentityResult.Success);
        }

        private static bool ContainsPersonalInfo(AppUser user, string password)
        {
            var email = user.Email ?? string.Empty;
            var atIndex = email.IndexOf('@');
            var personalInfo = new[]
            {
                email,
                atIndex > 0 ? email[..atIndex] : email,
                user.FullName,
                SystemName
            };

            var normalizedPassword = Normalize(password);
            return personalInfo
                .Select(Normalize)
                .Where(info => info.Length >= MinPersonalInfoLength)
                .Any(normalizedPassword.Contains);
        }

        // Bỏ dấu tiếng Việt, bỏ khoảng trắng, chữ thường: "Anh Thư" -> "anhthu"
        private static string Normalize(string value)
        {
            var builder = new StringBuilder(value.Length);
            foreach (var character in value.Normalize(NormalizationForm.FormD))
            {
                if (char.IsWhiteSpace(character)
                    || CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
                {
                    continue;
                }
                builder.Append(character switch
                {
                    'đ' or 'Đ' => 'd',
                    _ => char.ToLowerInvariant(character)
                });
            }
            return builder.ToString();
        }

        private static Task<IdentityResult> Fail(string code, string description)
        {
            return Task.FromResult(IdentityResult.Failed(new IdentityError { Code = code, Description = description }));
        }
    }
}
