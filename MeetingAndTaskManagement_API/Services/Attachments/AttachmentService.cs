using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Attachments;
using MeetingAndTaskManagement_API.Services.Files;
using MeetingAndTaskManagement_Contracts.DTO.Attachments;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Attachments
{
    public class AttachmentService : IAttachmentService
    {
        private readonly IAttachmentRepository _attachmentRepository;
        private readonly IAttachmentStorage _storage;
        private readonly IReadOnlyDictionary<AttachmentEntityType, IAttachmentTarget> _targets;
        private readonly TimeProvider _timeProvider;

        public AttachmentService(
            IAttachmentRepository attachmentRepository,
            IAttachmentStorage storage,
            IEnumerable<IAttachmentTarget> targets,
            TimeProvider timeProvider)
        {
            _attachmentRepository = attachmentRepository;
            _storage = storage;
            _targets = targets.ToDictionary(t => t.EntityType);
            _timeProvider = timeProvider;
        }

        public async Task<AttachmentListDTO> ListAsync(AttachmentEntityType entityType, int entityId, int userId, bool isAdmin)
        {
            var permissions = await GetPermissionsAsync(entityType, entityId, userId, isAdmin);
            var items = await _attachmentRepository.ListAsync(entityType, entityId);

            return new AttachmentListDTO
            {
                Items = items.Select(a => ToDTO(a, permissions, userId)).ToList(),
                CanUpload = permissions.CanUpload,
                MaxFiles = AttachmentFileRules.MaxFilesPerEntity,
                MaxFileBytes = AttachmentFileRules.MaxBytes
            };
        }

        public async Task<AttachmentDTO> UploadAsync(AttachmentEntityType entityType, int entityId, string fileName, string? contentType,
            long length, Stream content, int userId, bool isAdmin)
        {
            var permissions = await GetPermissionsAsync(entityType, entityId, userId, isAdmin);
            if (!permissions.CanUpload)
            {
                throw new AppException(ErrorCodes.Forbidden);
            }

            // Tên tệp có thể kèm đường dẫn của máy người gửi; chỉ giữ phần tên
            var cleanName = Path.GetFileName(fileName.Replace('\\', '/'));
            if (string.IsNullOrWhiteSpace(cleanName) || cleanName.Length > 255)
            {
                throw new AppException(ErrorCodes.ValidationError, "Tên tệp không hợp lệ hoặc dài quá 255 ký tự");
            }
            if (await _attachmentRepository.CountAsync(entityType, entityId) >= AttachmentFileRules.MaxFilesPerEntity)
            {
                throw new AppException(ErrorCodes.TooManyFiles, $"Tối đa {AttachmentFileRules.MaxFilesPerEntity} tệp cho mỗi cuộc họp hoặc công việc");
            }

            var head = new byte[AttachmentFileRules.HeadLength];
            var read = await content.ReadAtLeastAsync(head, head.Length, throwOnEndOfStream: false);
            var (extension, normalizedType) = AttachmentFileRules.Validate(cleanName, contentType, length, head.AsSpan(0, read));
            content.Position = 0;

            var storedPath = await _storage.SaveAsync(content, extension);
            var attachment = new Attachment
            {
                EntityType = entityType,
                EntityId = entityId,
                FileName = cleanName,
                StoredPath = storedPath,
                ContentType = normalizedType,
                SizeBytes = length,
                ScanStatus = AttachmentScanStatus.NotScanned,
                UploadedBy = userId,
                UploadedAt = _timeProvider.GetUtcNow().UtcDateTime
            };

            try
            {
                _attachmentRepository.Add(attachment);
                await _attachmentRepository.SaveChangesAsync();
            }
            catch
            {
                // Không để lại tệp mồ côi khi ghi CSDL thất bại
                _storage.Delete(storedPath);
                throw;
            }

            var saved = await _attachmentRepository.FindAsync(attachment.Id) ?? attachment;
            return ToDTO(saved, permissions, userId);
        }

        public async Task<AttachmentDownload> DownloadAsync(int id, int userId, bool isAdmin)
        {
            var attachment = await _attachmentRepository.FindAsync(id)
                ?? throw new AppException(ErrorCodes.NotFound, "Không tìm thấy tệp");
            await GetPermissionsAsync(attachment.EntityType, attachment.EntityId, userId, isAdmin);

            var stream = _storage.Open(attachment.StoredPath)
                ?? throw new AppException(ErrorCodes.NotFound, "Tệp không còn trên máy chủ");
            return new AttachmentDownload(stream, attachment.FileName, attachment.ContentType);
        }

        public async Task DeleteAsync(int id, int userId, bool isAdmin)
        {
            var attachment = await _attachmentRepository.FindAsync(id)
                ?? throw new AppException(ErrorCodes.NotFound, "Không tìm thấy tệp");
            var permissions = await GetPermissionsAsync(attachment.EntityType, attachment.EntityId, userId, isAdmin);
            if (!CanDelete(attachment, permissions, userId))
            {
                throw new AppException(ErrorCodes.Forbidden);
            }

            attachment.IsDeleted = true;
            await _attachmentRepository.SaveChangesAsync();
        }

        // Đối tượng không tồn tại hoặc không xem được → 404; loại đối tượng chưa hỗ trợ → 400
        private async Task<AttachmentPermissions> GetPermissionsAsync(AttachmentEntityType entityType, int entityId, int userId, bool isAdmin)
        {
            if (!_targets.TryGetValue(entityType, out var target))
            {
                throw new AppException(ErrorCodes.ValidationError, "Loại đối tượng này chưa hỗ trợ tệp đính kèm");
            }

            return await target.GetPermissionsAsync(entityId, userId, isAdmin)
                ?? throw new AppException(ErrorCodes.NotFound);
        }

        // Người có quyền xóa mọi tệp, hoặc người tải lên xóa tệp của chính mình (SRS 3B.1, 3B.3)
        private static bool CanDelete(Attachment attachment, AttachmentPermissions permissions, int userId)
        {
            return permissions.CanDeleteAny || attachment.UploadedBy == userId;
        }

        private static AttachmentDTO ToDTO(Attachment attachment, AttachmentPermissions permissions, int userId)
        {
            return new AttachmentDTO
            {
                Id = attachment.Id,
                EntityType = attachment.EntityType,
                EntityId = attachment.EntityId,
                FileName = attachment.FileName,
                ContentType = attachment.ContentType,
                SizeBytes = attachment.SizeBytes,
                UploadedBy = attachment.UploadedBy,
                UploadedByName = attachment.Uploader == null ? string.Empty : DisplayName(attachment.Uploader),
                UploadedAt = attachment.UploadedAt,
                CanDelete = CanDelete(attachment, permissions, userId)
            };
        }

        // BR-GEN-03
        private static string DisplayName(AppUser user)
        {
            if (user.IsAnonymized)
            {
                return "Người dùng đã xóa";
            }
            return user.IsActive ? user.FullName : $"{user.FullName} (đã vô hiệu)";
        }
    }
}
