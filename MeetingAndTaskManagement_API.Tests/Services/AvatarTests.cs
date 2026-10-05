using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Files;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;

namespace MeetingAndTaskManagement_API.Tests.Services
{
    public class AvatarFileRulesTests
    {
        private static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        private static readonly byte[] Jpeg = { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46 };

        [Theory]
        [InlineData("a.png", "image/png", "png")]
        [InlineData("A.PNG", "IMAGE/PNG", "png")]
        public void Validate_AcceptsPng(string name, string mime, string expected)
        {
            Assert.Equal(expected, AvatarFileRules.Validate(name, mime, 1000, Png));
        }

        [Theory]
        [InlineData("a.jpg", "image/jpeg")]
        [InlineData("a.jpeg", "image/jpeg")]
        [InlineData("a.JPG", "image/jpg")]
        [InlineData("a.jpg", "image/jpeg; charset=binary")]
        public void Validate_AcceptsJpegAndNormalizesExtension(string name, string mime)
        {
            Assert.Equal("jpg", AvatarFileRules.Validate(name, mime, 1000, Jpeg));
        }

        [Fact]
        public void Validate_AcceptsExactlyTwoMegabytes_AndRejectsOneByteMore()
        {
            Assert.Equal("png", AvatarFileRules.Validate("a.png", "image/png", AvatarFileRules.MaxBytes, Png));

            var exception = Assert.Throws<AppException>(() => AvatarFileRules.Validate("a.png", "image/png", AvatarFileRules.MaxBytes + 1, Png));
            Assert.Equal(ErrorCodes.FileTooLarge, exception.Code);
        }

        [Theory]
        [InlineData("a.gif", "image/gif")]
        [InlineData("a.pdf", "application/pdf")]
        [InlineData("a.png", "image/jpeg")]          // MIME không khớp phần mở rộng
        [InlineData("a.jpg", "image/png")]
        [InlineData("a", "image/png")]               // không có phần mở rộng
        [InlineData("a.png", null)]                  // thiếu MIME
        [InlineData("a.png.exe", "image/png")]
        public void Validate_RejectsWrongExtensionOrMime(string name, string? mime)
        {
            var exception = Assert.Throws<AppException>(() => AvatarFileRules.Validate(name, mime, 1000, Png));

            Assert.Equal(ErrorCodes.FileTypeNotAllowed, exception.Code);
        }

        [Fact]
        public void Validate_RejectsContentWhoseSignatureDoesNotMatchExtension()
        {
            // Đổi đuôi .png cho một tệp JPEG, và tệp văn bản đổi đuôi thành ảnh
            Assert.Equal(ErrorCodes.FileTypeNotAllowed,
                Assert.Throws<AppException>(() => AvatarFileRules.Validate("a.png", "image/png", 1000, Jpeg)).Code);
            Assert.Equal(ErrorCodes.FileTypeNotAllowed,
                Assert.Throws<AppException>(() => AvatarFileRules.Validate("a.jpg", "image/jpeg", 1000, Png)).Code);
            Assert.Equal(ErrorCodes.FileTypeNotAllowed,
                Assert.Throws<AppException>(() => AvatarFileRules.Validate("a.png", "image/png", 5, "hello"u8)).Code);
        }

        [Fact]
        public void Validate_RejectsEmptyFile()
        {
            var exception = Assert.Throws<AppException>(() => AvatarFileRules.Validate("a.png", "image/png", 0, ReadOnlySpan<byte>.Empty));

            Assert.Equal(ErrorCodes.FileTypeNotAllowed, exception.Code);
        }

        [Theory]
        [InlineData("2026/10/abc.png", "image/png")]
        [InlineData("2026/10/abc.jpg", "image/jpeg")]
        public void ContentTypeOf_FollowsStoredExtension(string path, string expected)
        {
            Assert.Equal(expected, AvatarFileRules.ContentTypeOf(path));
        }
    }

    public class LocalAvatarStorageTests : IDisposable
    {
        private readonly string _contentRoot = Path.Combine(Path.GetTempPath(), "mtms-test-" + Guid.NewGuid().ToString("N"));
        private readonly LocalAvatarStorage _storage;

        public LocalAvatarStorageTests()
        {
            Directory.CreateDirectory(_contentRoot);
            _storage = new LocalAvatarStorage(new FakeEnvironment(_contentRoot), NullLogger<LocalAvatarStorage>.Instance);
        }

        public void Dispose()
        {
            if (Directory.Exists(_contentRoot))
            {
                Directory.Delete(_contentRoot, recursive: true);
            }
        }

        [Fact]
        public async Task Save_WritesFileUnderYearMonthWithGuidName_AndOpenReadsItBack()
        {
            var path = await _storage.SaveAsync(new MemoryStream(new byte[] { 1, 2, 3 }), "png");

            Assert.Matches(@"^\d{4}/\d{2}/[0-9a-f]{32}\.png$", path);
            using var stream = _storage.Open(path);
            Assert.NotNull(stream);
            var buffer = new MemoryStream();
            await stream!.CopyToAsync(buffer);
            Assert.Equal(new byte[] { 1, 2, 3 }, buffer.ToArray());
        }

        [Fact]
        public async Task Save_TwiceProducesDifferentPaths()
        {
            var first = await _storage.SaveAsync(new MemoryStream(new byte[] { 1 }), "jpg");
            var second = await _storage.SaveAsync(new MemoryStream(new byte[] { 1 }), "jpg");

            Assert.NotEqual(first, second);
        }

        [Fact]
        public async Task Delete_RemovesFile_AndOpenThenReturnsNull()
        {
            var path = await _storage.SaveAsync(new MemoryStream(new byte[] { 1 }), "png");

            _storage.Delete(path);

            Assert.Null(_storage.Open(path));
            _storage.Delete(path); // xóa lần nữa không lỗi
        }

        [Theory]
        [InlineData("../outside.png")]
        [InlineData("2026/10/../../../outside.png")]
        public void Open_And_Delete_RejectPathsOutsideUploadsFolder(string path)
        {
            Assert.Throws<InvalidOperationException>(() => _storage.Open(path));
            Assert.Throws<InvalidOperationException>(() => _storage.Delete(path));
        }

        private class FakeEnvironment : IWebHostEnvironment
        {
            public FakeEnvironment(string contentRoot)
            {
                ContentRootPath = contentRoot;
            }

            public string ApplicationName { get; set; } = "Tests";
            public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
            public string WebRootPath { get; set; } = string.Empty;
            public string EnvironmentName { get; set; } = "Development";
            public string ContentRootPath { get; set; }
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        }
    }
}
