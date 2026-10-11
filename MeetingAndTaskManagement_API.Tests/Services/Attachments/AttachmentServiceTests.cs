using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Attachments;
using MeetingAndTaskManagement_API.Services.Attachments;
using MeetingAndTaskManagement_API.Services.Files;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Tests.Services.Attachments
{
    public class AttachmentServiceTests
    {
        private const int MeetingId = 7;
        private const int Host = 1;
        private const int Member = 4;

        private static readonly byte[] PdfBytes = { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x37, 0x0A, 0x25 };

        private static (AttachmentService Service, FakeAttachmentRepository Repository, FakeAttachmentStorage Storage, FakeTarget Target) Create()
        {
            var repository = new FakeAttachmentRepository();
            var storage = new FakeAttachmentStorage();
            var target = new FakeTarget();
            var service = new AttachmentService(repository, storage, new[] { target }, TimeProvider.System);
            return (service, repository, storage, target);
        }

        private static Task<MeetingAndTaskManagement_Contracts.DTO.Attachments.AttachmentDTO> Upload(
            AttachmentService service, int userId = Host, string fileName = "Bien-ban-giao-ban.pdf", string contentType = "application/pdf",
            byte[]? bytes = null, AttachmentEntityType entityType = AttachmentEntityType.Meeting, int entityId = MeetingId)
        {
            bytes ??= PdfBytes;
            return service.UploadAsync(entityType, entityId, fileName, contentType, bytes.Length, new MemoryStream(bytes), userId, false);
        }

        private static async Task AssertErrorAsync(string code, Func<Task> action)
        {
            var exception = await Assert.ThrowsAsync<AppException>(action);
            Assert.Equal(code, exception.Code);
        }

        [Fact]
        public async Task Upload_StoresTheFileAndTheRecord_KeepingTheOriginalNameOnlyInTheDatabase()
        {
            var (service, repository, storage, _) = Create();

            var result = await Upload(service, fileName: "Bien-ban-giao-ban.pdf");

            var attachment = Assert.Single(repository.Attachments);
            Assert.Equal("Bien-ban-giao-ban.pdf", result.FileName);
            Assert.Equal(AttachmentEntityType.Meeting, attachment.EntityType);
            Assert.Equal(MeetingId, attachment.EntityId);
            Assert.Equal(Host, attachment.UploadedBy);
            Assert.Equal(PdfBytes.Length, attachment.SizeBytes);
            Assert.Equal(AttachmentScanStatus.NotScanned, attachment.ScanStatus);
            Assert.EndsWith(".pdf", attachment.StoredPath);
            Assert.DoesNotContain("Bien-ban", attachment.StoredPath);
            Assert.Equal(PdfBytes, storage.Files[attachment.StoredPath]);
        }

        [Fact]
        public async Task Upload_StripsAnyFolderFromTheFileName()
        {
            var (service, repository, _, _) = Create();

            await Upload(service, fileName: @"C:\Users\thu\Documents\..\bao-cao.pdf");

            Assert.Equal("bao-cao.pdf", repository.Attachments.Single().FileName);
        }

        [Fact]
        public async Task Upload_RejectsWrongTypeOrSignature_AndStoresNothing()
        {
            var (service, repository, storage, _) = Create();

            await AssertErrorAsync(ErrorCodes.FileTypeNotAllowed, () => Upload(service, fileName: "setup.exe", contentType: "application/octet-stream"));
            await AssertErrorAsync(ErrorCodes.FileTypeNotAllowed, () => Upload(service, bytes: new byte[] { 0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00 }));

            Assert.Empty(repository.Attachments);
            Assert.Empty(storage.Files);
        }

        [Fact]
        public async Task Upload_RejectsFilesOverTheLimit()
        {
            var (service, repository, storage, _) = Create();

            await AssertErrorAsync(ErrorCodes.FileTooLarge, () => service.UploadAsync(
                AttachmentEntityType.Meeting, MeetingId, "lon.pdf", "application/pdf", AttachmentFileRules.MaxBytes + 1, new MemoryStream(PdfBytes), Host, false));

            Assert.Empty(repository.Attachments);
            Assert.Empty(storage.Files);
        }

        [Fact]
        public async Task Upload_RejectsThe26thFile()
        {
            var (service, repository, _, _) = Create();
            for (var i = 0; i < AttachmentFileRules.MaxFilesPerEntity; i++)
            {
                repository.Attachments.Add(new Attachment { Id = i + 1, EntityType = AttachmentEntityType.Meeting, EntityId = MeetingId, FileName = $"{i}.pdf" });
            }

            await AssertErrorAsync(ErrorCodes.TooManyFiles, () => Upload(service));

            Assert.Equal(AttachmentFileRules.MaxFilesPerEntity, repository.Attachments.Count);
        }

        [Fact]
        public async Task Upload_DeletedFilesDoNotCountTowardsTheLimit_AndOtherMeetingsAreSeparate()
        {
            var (service, repository, _, _) = Create();
            for (var i = 0; i < AttachmentFileRules.MaxFilesPerEntity; i++)
            {
                repository.Attachments.Add(new Attachment { Id = i + 1, EntityType = AttachmentEntityType.Meeting, EntityId = MeetingId, IsDeleted = i == 0 });
            }

            await Upload(service);
            await AssertErrorAsync(ErrorCodes.TooManyFiles, () => Upload(service));
        }

        [Fact]
        public async Task Upload_WithoutPermission_IsForbidden_AndWhenTheObjectIsNotVisible_NotFound()
        {
            var (service, repository, _, target) = Create();
            target.CanUpload = false;
            await AssertErrorAsync(ErrorCodes.Forbidden, () => Upload(service, Member));

            target.Visible = false;
            await AssertErrorAsync(ErrorCodes.NotFound, () => Upload(service, Member));

            Assert.Empty(repository.Attachments);
        }

        [Fact]
        public async Task Upload_ToAnObjectTypeNobodyHandlesYet_IsAValidationError()
        {
            var (service, _, _, _) = Create();

            await AssertErrorAsync(ErrorCodes.ValidationError, () => Upload(service, entityType: AttachmentEntityType.Task));
        }

        [Fact]
        public async Task Upload_WhenSavingTheRecordFails_RemovesTheStoredFile()
        {
            var (service, repository, storage, _) = Create();
            repository.FailOnSave = true;

            await Assert.ThrowsAsync<InvalidOperationException>(() => Upload(service));

            Assert.Empty(storage.Files);
        }

        [Fact]
        public async Task List_ReturnsTheFilesWithUploaderAndPermissions()
        {
            var (service, repository, _, target) = Create();
            repository.Attachments.Add(new Attachment
            {
                Id = 1, EntityType = AttachmentEntityType.Meeting, EntityId = MeetingId, FileName = "a.pdf", UploadedBy = Member,
                Uploader = new AppUser { Id = Member, FullName = "Lê Thị Hồng Nhung", IsActive = true }, UploadedAt = DateTime.UtcNow
            });
            repository.Attachments.Add(new Attachment
            {
                Id = 2, EntityType = AttachmentEntityType.Meeting, EntityId = MeetingId, FileName = "b.pdf", UploadedBy = 9,
                Uploader = new AppUser { Id = 9, FullName = "Phạm Quốc Bảo", IsActive = true }, UploadedAt = DateTime.UtcNow
            });
            repository.Attachments.Add(new Attachment { Id = 3, EntityType = AttachmentEntityType.Meeting, EntityId = 99, FileName = "khac.pdf" });
            target.CanDeleteAny = false;

            var result = await service.ListAsync(AttachmentEntityType.Meeting, MeetingId, Member, false);

            Assert.Equal(new[] { "a.pdf", "b.pdf" }, result.Items.Select(i => i.FileName).OrderBy(n => n));
            Assert.Equal("Lê Thị Hồng Nhung", result.Items.Single(i => i.Id == 1).UploadedByName);
            Assert.True(result.Items.Single(i => i.Id == 1).CanDelete);
            Assert.False(result.Items.Single(i => i.Id == 2).CanDelete);
            Assert.True(result.CanUpload);
            Assert.Equal(25, result.MaxFiles);
            Assert.Equal(10 * 1024 * 1024, result.MaxFileBytes);
        }

        [Fact]
        public async Task List_OfAnObjectThePersonCannotSee_IsNotFound()
        {
            var (service, _, _, target) = Create();
            target.Visible = false;

            await AssertErrorAsync(ErrorCodes.NotFound, () => service.ListAsync(AttachmentEntityType.Meeting, MeetingId, 99, false));
        }

        [Fact]
        public async Task Download_ReturnsTheStoredContentWithTheOriginalName()
        {
            var (service, _, _, _) = Create();
            var uploaded = await Upload(service, fileName: "Bien-ban.pdf");

            var download = await service.DownloadAsync(uploaded.Id, Member, false);

            Assert.Equal("Bien-ban.pdf", download.FileName);
            Assert.Equal("application/pdf", download.ContentType);
            using var memory = new MemoryStream();
            await download.Content.CopyToAsync(memory);
            Assert.Equal(PdfBytes, memory.ToArray());
        }

        [Fact]
        public async Task Download_UnknownDeletedOrInvisible_IsNotFound()
        {
            var (service, repository, _, target) = Create();
            var uploaded = await Upload(service);

            await AssertErrorAsync(ErrorCodes.NotFound, () => service.DownloadAsync(999, Host, false));
            target.Visible = false;
            await AssertErrorAsync(ErrorCodes.NotFound, () => service.DownloadAsync(uploaded.Id, 99, false));
            target.Visible = true;
            repository.Attachments.Single().IsDeleted = true;
            await AssertErrorAsync(ErrorCodes.NotFound, () => service.DownloadAsync(uploaded.Id, Host, false));
        }

        [Fact]
        public async Task Delete_ByAPersonWhoMayDeleteAnyFile_SoftDeletesAndKeepsTheStoredFile()
        {
            var (service, repository, storage, _) = Create();
            var uploaded = await Upload(service, Member);

            await service.DeleteAsync(uploaded.Id, Host, false);

            Assert.True(repository.Attachments.Single().IsDeleted);
            Assert.Single(storage.Files);
        }

        [Fact]
        public async Task Delete_OtherPeopleCanOnlyDeleteTheirOwnFiles()
        {
            var (service, repository, _, target) = Create();
            target.CanDeleteAny = false;
            var own = await Upload(service, Member);
            var others = await Upload(service, Host);

            await AssertErrorAsync(ErrorCodes.Forbidden, () => service.DeleteAsync(others.Id, Member, false));
            await service.DeleteAsync(own.Id, Member, false);

            Assert.False(repository.Attachments.Single(a => a.Id == others.Id).IsDeleted);
            Assert.True(repository.Attachments.Single(a => a.Id == own.Id).IsDeleted);
        }

        [Fact]
        public async Task Delete_UnknownOrInvisible_IsNotFound()
        {
            var (service, _, _, target) = Create();
            var uploaded = await Upload(service);

            await AssertErrorAsync(ErrorCodes.NotFound, () => service.DeleteAsync(999, Host, false));
            target.Visible = false;
            await AssertErrorAsync(ErrorCodes.NotFound, () => service.DeleteAsync(uploaded.Id, 99, false));
        }

        private class FakeTarget : IAttachmentTarget
        {
            public bool Visible { get; set; } = true;
            public bool CanUpload { get; set; } = true;
            public bool CanDeleteAny { get; set; } = true;

            public AttachmentEntityType EntityType => AttachmentEntityType.Meeting;

            public Task<AttachmentPermissions?> GetPermissionsAsync(int entityId, int userId, bool isAdmin) =>
                Task.FromResult(Visible ? new AttachmentPermissions(CanUpload, CanDeleteAny) : null);
        }

        private class FakeAttachmentStorage : IAttachmentStorage
        {
            public Dictionary<string, byte[]> Files { get; } = new();

            public async Task<string> SaveAsync(Stream content, string extension)
            {
                using var memory = new MemoryStream();
                await content.CopyToAsync(memory);
                var path = $"2026/10/{Guid.NewGuid():N}.{extension}";
                Files[path] = memory.ToArray();
                return path;
            }

            public Stream? Open(string relativePath) => Files.TryGetValue(relativePath, out var bytes) ? new MemoryStream(bytes) : null;

            public void Delete(string relativePath) => Files.Remove(relativePath);
        }

        private class FakeAttachmentRepository : IAttachmentRepository
        {
            private readonly List<Attachment> _pending = new();
            private int _nextId = 1000;

            public List<Attachment> Attachments { get; } = new();
            public bool FailOnSave { get; set; }

            public Task<List<Attachment>> ListAsync(AttachmentEntityType entityType, int entityId) =>
                Task.FromResult(Attachments.Where(a => !a.IsDeleted && a.EntityType == entityType && a.EntityId == entityId)
                    .OrderByDescending(a => a.UploadedAt).ToList());

            public Task<int> CountAsync(AttachmentEntityType entityType, int entityId) =>
                Task.FromResult(Attachments.Count(a => !a.IsDeleted && a.EntityType == entityType && a.EntityId == entityId));

            public Task<Attachment?> FindAsync(int id) =>
                Task.FromResult(Attachments.FirstOrDefault(a => !a.IsDeleted && a.Id == id));

            public void Add(Attachment attachment) => _pending.Add(attachment);

            public Task SaveChangesAsync()
            {
                if (FailOnSave)
                {
                    throw new InvalidOperationException("Lỗi giả lập khi lưu");
                }

                foreach (var attachment in _pending)
                {
                    attachment.Id = _nextId++;
                    attachment.Uploader ??= new AppUser { Id = attachment.UploadedBy, FullName = $"Người dùng {attachment.UploadedBy}", IsActive = true };
                }
                Attachments.AddRange(_pending);
                _pending.Clear();
                return Task.CompletedTask;
            }
        }
    }
}
