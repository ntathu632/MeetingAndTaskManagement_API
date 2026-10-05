namespace MeetingAndTaskManagement_API.Services.Auth
{
    // BR-AUTH-01, SRS 2.7: danh sách 100k mật khẩu phổ biến của NCSC, nạp một lần khi khởi động
    public class CommonPasswordList : ICommonPasswordList
    {
        private const string FileName = "100k-most-used-passwords-NCSC.txt";

        private readonly HashSet<string> _passwords;

        public CommonPasswordList()
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", FileName);

            // Mật khẩu ngắn hơn độ dài tối thiểu đã bị chặn bởi quy tắc độ dài nên không cần nạp
            _passwords = File.ReadLines(path)
                .Where(line => line.Length >= PasswordPolicyValidator.MinLength)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        public bool Contains(string password)
        {
            return _passwords.Contains(password);
        }
    }
}
