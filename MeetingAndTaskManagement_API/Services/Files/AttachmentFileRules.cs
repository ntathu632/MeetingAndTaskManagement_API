using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Files
{
    // BR-FILE-01: phần mở rộng thuộc danh sách cho phép, MIME khớp phần mở rộng và chữ ký đầu tệp (magic bytes) khớp
    public static class AttachmentFileRules
    {
        public const long MaxBytes = 10 * 1024 * 1024;
        public const int MaxFilesPerEntity = 25;

        // Số byte đầu tệp cần để nhận ra mọi chữ ký bên dưới
        public const int HeadLength = 8;

        private static readonly byte[] PdfSignature = { 0x25, 0x50, 0x44, 0x46, 0x2D };
        // docx, xlsx, pptx đều là tệp nén ZIP
        private static readonly byte[] ZipSignature = { 0x50, 0x4B, 0x03, 0x04 };
        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        private static readonly byte[] JpegSignature = { 0xFF, 0xD8, 0xFF };

        private record FileKind(string[] MimeTypes, byte[] Signature, string ContentType);

        private static readonly Dictionary<string, FileKind> Kinds = new()
        {
            ["pdf"] = new(["application/pdf"], PdfSignature, "application/pdf"),
            ["docx"] = new(["application/vnd.openxmlformats-officedocument.wordprocessingml.document"], ZipSignature,
                "application/vnd.openxmlformats-officedocument.wordprocessingml.document"),
            ["xlsx"] = new(["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"], ZipSignature,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"),
            ["pptx"] = new(["application/vnd.openxmlformats-officedocument.presentationml.presentation"], ZipSignature,
                "application/vnd.openxmlformats-officedocument.presentationml.presentation"),
            ["png"] = new(["image/png"], PngSignature, "image/png"),
            ["jpg"] = new(["image/jpeg", "image/jpg"], JpegSignature, "image/jpeg"),
            ["jpeg"] = new(["image/jpeg", "image/jpg"], JpegSignature, "image/jpeg")
        };

        // Trả về phần mở rộng chuẩn hóa dùng để đặt tên tệp lưu và loại nội dung chuẩn của tệp
        public static (string Extension, string ContentType) Validate(string fileName, string? contentType, long length, ReadOnlySpan<byte> head)
        {
            if (length > MaxBytes)
            {
                throw new AppException(ErrorCodes.FileTooLarge);
            }

            var extension = Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();
            var mime = contentType?.Split(';')[0].Trim().ToLowerInvariant();

            if (!Kinds.TryGetValue(extension, out var kind) || mime == null || !kind.MimeTypes.Contains(mime) || !head.StartsWith(kind.Signature))
            {
                throw new AppException(ErrorCodes.FileTypeNotAllowed);
            }
            return (extension, kind.ContentType);
        }
    }
}
