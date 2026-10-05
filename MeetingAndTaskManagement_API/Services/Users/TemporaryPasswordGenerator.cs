using System.Security.Cryptography;

namespace MeetingAndTaskManagement_API.Services.Users
{
    // BR-AUTH-01: mật khẩu tạm do hệ thống sinh dài 16 ký tự ngẫu nhiên
    public static class TemporaryPasswordGenerator
    {
        public const int Length = 16;

        // Bỏ các ký tự dễ nhầm khi đọc hoặc gõ lại (0/O, 1/l/I)
        public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";

        public static string Generate()
        {
            var chars = new char[Length];
            for (var i = 0; i < chars.Length; i++)
            {
                chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
            }
            return new string(chars);
        }
    }
}
