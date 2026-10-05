using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Files
{
    // BR-FILE-02: ảnh đại diện png/jpg, tối đa 2 MB. Theo BR-FILE-01 phải khớp cả phần mở rộng, MIME và chữ ký đầu tệp
    public static class AvatarFileRules
    {
        public const long MaxBytes = 2 * 1024 * 1024;

        // Số byte đầu tệp cần để nhận ra chữ ký của PNG
        public const int HeadLength = 8;

        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        private static readonly byte[] JpegSignature = { 0xFF, 0xD8, 0xFF };

        // Trả về phần mở rộng chuẩn hóa ("png" hoặc "jpg") dùng để đặt tên tệp lưu
        public static string Validate(string fileName, string? contentType, long length, ReadOnlySpan<byte> head)
        {
            if (length > MaxBytes)
            {
                throw new AppException(ErrorCodes.FileTooLarge);
            }

            var extension = Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();
            var mime = contentType?.Split(';')[0].Trim().ToLowerInvariant();

            var isPng = extension == "png" && mime == "image/png" && head.StartsWith(PngSignature);
            var isJpeg = extension is "jpg" or "jpeg" && mime is "image/jpeg" or "image/jpg" && head.StartsWith(JpegSignature);

            if (!isPng && !isJpeg)
            {
                throw new AppException(ErrorCodes.FileTypeNotAllowed);
            }
            return isPng ? "png" : "jpg";
        }

        public static string ContentTypeOf(string storedPath)
        {
            return Path.GetExtension(storedPath).Equals(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg";
        }
    }
}
