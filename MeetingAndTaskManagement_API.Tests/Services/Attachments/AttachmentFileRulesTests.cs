using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Files;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Tests.Services.Attachments
{
    public class AttachmentFileRulesTests
    {
        private static readonly byte[] Pdf = { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x37 };
        private static readonly byte[] Zip = { 0x50, 0x4B, 0x03, 0x04, 0x14, 0x00, 0x06, 0x00 };
        private static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        private static readonly byte[] Jpeg = { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46 };

        private const string Docx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
        private const string Xlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
        private const string Pptx = "application/vnd.openxmlformats-officedocument.presentationml.presentation";

        [Fact]
        public void Accepts_EveryAllowedKind_WhenExtensionMimeAndSignatureAgree()
        {
            Assert.Equal(("pdf", "application/pdf"), AttachmentFileRules.Validate("Bien-ban.pdf", "application/pdf", 1000, Pdf));
            Assert.Equal(("docx", Docx), AttachmentFileRules.Validate("Tai lieu.DOCX", Docx, 1000, Zip));
            Assert.Equal(("xlsx", Xlsx), AttachmentFileRules.Validate("so-lieu.xlsx", Xlsx, 1000, Zip));
            Assert.Equal(("pptx", Pptx), AttachmentFileRules.Validate("trinh-bay.pptx", Pptx, 1000, Zip));
            Assert.Equal(("png", "image/png"), AttachmentFileRules.Validate("so-do.png", "image/png", 1000, Png));
            Assert.Equal(("jpg", "image/jpeg"), AttachmentFileRules.Validate("anh.jpg", "image/jpeg", 1000, Jpeg));
            Assert.Equal(("jpeg", "image/jpeg"), AttachmentFileRules.Validate("anh.jpeg", "image/jpg", 1000, Jpeg));
        }

        [Fact]
        public void Accepts_MimeWithParametersAndAnyCase()
        {
            var result = AttachmentFileRules.Validate("a.pdf", "Application/PDF; charset=binary", 1000, Pdf);

            Assert.Equal("pdf", result.Extension);
        }

        [Theory]
        [InlineData("virus.exe", "application/pdf")]
        [InlineData("noextension", "application/pdf")]
        [InlineData("a.pdf", "text/plain")]
        [InlineData("a.pdf", null)]
        [InlineData("a.png", "application/pdf")]
        public void Rejects_WhenExtensionOrMimeIsNotAllowedOrDoesNotMatch(string fileName, string? mime)
        {
            var exception = Assert.Throws<AppException>(() => AttachmentFileRules.Validate(fileName, mime, 1000, Pdf));

            Assert.Equal(ErrorCodes.FileTypeNotAllowed, exception.Code);
        }

        [Fact]
        public void Rejects_AnExecutableRenamedToPdf_BecauseTheSignatureDoesNotMatch()
        {
            var executable = new byte[] { 0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00 };

            var exception = Assert.Throws<AppException>(() => AttachmentFileRules.Validate("tai-lieu.pdf", "application/pdf", 1000, executable));

            Assert.Equal(ErrorCodes.FileTypeNotAllowed, exception.Code);
        }

        [Fact]
        public void Rejects_AZipSignatureUnderAnImageExtension()
        {
            var exception = Assert.Throws<AppException>(() => AttachmentFileRules.Validate("anh.png", "image/png", 1000, Zip));

            Assert.Equal(ErrorCodes.FileTypeNotAllowed, exception.Code);
        }

        [Fact]
        public void Rejects_FilesOverTenMegabytes_ButAcceptsExactlyTen()
        {
            var tooLarge = Assert.Throws<AppException>(() =>
                AttachmentFileRules.Validate("a.pdf", "application/pdf", AttachmentFileRules.MaxBytes + 1, Pdf));
            var exact = AttachmentFileRules.Validate("a.pdf", "application/pdf", AttachmentFileRules.MaxBytes, Pdf);

            Assert.Equal(ErrorCodes.FileTooLarge, tooLarge.Code);
            Assert.Equal("pdf", exact.Extension);
        }

        [Fact]
        public void Rejects_ATooShortFile()
        {
            var exception = Assert.Throws<AppException>(() => AttachmentFileRules.Validate("a.pdf", "application/pdf", 2, new byte[] { 0x25, 0x50 }));

            Assert.Equal(ErrorCodes.FileTypeNotAllowed, exception.Code);
        }
    }
}
