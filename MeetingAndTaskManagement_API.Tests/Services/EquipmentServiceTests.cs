using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Rooms;
using MeetingAndTaskManagement_API.Services.Rooms;
using MeetingAndTaskManagement_Contracts.DTO.Rooms;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using MeetingAndTaskManagement_API.Tests.Services.System;

namespace MeetingAndTaskManagement_API.Tests.Services
{
    public class EquipmentServiceTests
    {
        private static List<Equipment> SampleEquipment() => new()
        {
            new Equipment { Id = 1, Name = "Máy chiếu", IsActive = true },
            new Equipment { Id = 2, Name = "Loa", IsActive = true },
            new Equipment { Id = 3, Name = "Bảng từ cũ", IsActive = false }
        };

        private static SaveEquipmentRequestDTO Request(string name) => new() { Name = name };

        [Fact]
        public async Task GetAll_ReturnsOnlyActiveSortedByName_UnlessIncludeInactive()
        {
            var service = new EquipmentService(new FakeEquipmentRepository(SampleEquipment()), new RecordingActivityLogService());

            var active = await service.GetAllAsync(includeInactive: false);
            var all = await service.GetAllAsync(includeInactive: true);

            Assert.Equal(new[] { "Loa", "Máy chiếu" }, active.Select(e => e.Name));
            Assert.Equal(new[] { "Bảng từ cũ", "Loa", "Máy chiếu" }, all.Select(e => e.Name));
        }

        [Fact]
        public async Task Get_ThrowsNotFoundForUnknownId()
        {
            var service = new EquipmentService(new FakeEquipmentRepository(SampleEquipment()), new RecordingActivityLogService());

            var exception = await Assert.ThrowsAsync<AppException>(() => service.GetAsync(99));

            Assert.Equal(ErrorCodes.NotFound, exception.Code);
        }

        [Fact]
        public async Task Create_AddsActiveEquipment()
        {
            var repository = new FakeEquipmentRepository(SampleEquipment());
            var service = new EquipmentService(repository, new RecordingActivityLogService());

            var created = await service.CreateAsync(Request("Micro"));

            Assert.Equal("Micro", created.Name);
            Assert.True(created.IsActive);
            Assert.Equal(1, repository.SaveCount);
            Assert.Contains(repository.Items, e => e.Name == "Micro");
        }

        [Fact]
        public async Task Create_RejectsDuplicateNameIgnoringCase()
        {
            var repository = new FakeEquipmentRepository(SampleEquipment());
            var service = new EquipmentService(repository, new RecordingActivityLogService());

            var exception = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(Request("máy CHIẾU")));

            Assert.Equal(ErrorCodes.EquipmentNameExists, exception.Code);
            Assert.Equal(0, repository.SaveCount);
        }

        [Fact]
        public async Task Create_RejectsNameUsedByInactiveEquipment()
        {
            var service = new EquipmentService(new FakeEquipmentRepository(SampleEquipment()), new RecordingActivityLogService());

            var exception = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(Request("Bảng từ cũ")));

            Assert.Equal(ErrorCodes.EquipmentNameExists, exception.Code);
        }

        [Fact]
        public async Task Update_RenamesEquipment_AndAllowsKeepingOwnName()
        {
            var repository = new FakeEquipmentRepository(SampleEquipment());
            var service = new EquipmentService(repository, new RecordingActivityLogService());

            var sameName = await service.UpdateAsync(1, Request("Máy chiếu"));
            var renamed = await service.UpdateAsync(1, Request("Máy chiếu 4K"));

            Assert.Equal("Máy chiếu", sameName.Name);
            Assert.Equal("Máy chiếu 4K", renamed.Name);
            Assert.Equal("Máy chiếu 4K", repository.Items.Single(e => e.Id == 1).Name);
        }

        [Fact]
        public async Task Update_RejectsNameOfAnotherEquipment_AndThrowsNotFoundForUnknownId()
        {
            var service = new EquipmentService(new FakeEquipmentRepository(SampleEquipment()), new RecordingActivityLogService());

            var duplicate = await Assert.ThrowsAsync<AppException>(() => service.UpdateAsync(1, Request("Loa")));
            var missing = await Assert.ThrowsAsync<AppException>(() => service.UpdateAsync(99, Request("Micro")));

            Assert.Equal(ErrorCodes.EquipmentNameExists, duplicate.Code);
            Assert.Equal(ErrorCodes.NotFound, missing.Code);
        }

        [Fact]
        public async Task SetActive_DeactivatesAndReactivates()
        {
            var repository = new FakeEquipmentRepository(SampleEquipment());
            var service = new EquipmentService(repository, new RecordingActivityLogService());

            var deactivated = await service.SetActiveAsync(1, isActive: false);
            var reactivated = await service.SetActiveAsync(1, isActive: true);

            Assert.False(deactivated.IsActive);
            Assert.True(reactivated.IsActive);
            Assert.Equal(2, repository.SaveCount);
        }

        [Fact]
        public async Task SetActive_DoesNotSaveWhenStateIsUnchanged_AndThrowsNotFoundForUnknownId()
        {
            var repository = new FakeEquipmentRepository(SampleEquipment());
            var service = new EquipmentService(repository, new RecordingActivityLogService());

            await service.SetActiveAsync(1, isActive: true);
            var missing = await Assert.ThrowsAsync<AppException>(() => service.SetActiveAsync(99, isActive: false));

            Assert.Equal(0, repository.SaveCount);
            Assert.Equal(ErrorCodes.NotFound, missing.Code);
        }

        [Fact]
        public async Task Deactivate_WritesActivityLog_ButReactivateDoesNot()
        {
            var activityLog = new RecordingActivityLogService();
            var service = new EquipmentService(new FakeEquipmentRepository(SampleEquipment()), activityLog);

            await service.SetActiveAsync(1, isActive: false);
            await service.SetActiveAsync(1, isActive: true);

            var entry = Assert.Single(activityLog.Entries);
            Assert.Equal(ActivityActions.EquipmentDeactivated, entry.Action);
            Assert.Equal(1, entry.EntityId);
        }

        private class FakeEquipmentRepository : IEquipmentRepository
        {
            public FakeEquipmentRepository(List<Equipment> items)
            {
                Items = items;
            }

            public List<Equipment> Items { get; }
            public int SaveCount { get; private set; }

            public Task<List<Equipment>> GetAllAsync(bool includeInactive)
            {
                return Task.FromResult(Items
                    .Where(e => includeInactive || e.IsActive)
                    .OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList());
            }

            public Task<Equipment?> GetByIdAsync(int id)
            {
                return Task.FromResult(Items.FirstOrDefault(e => e.Id == id));
            }

            public Task<Equipment?> GetTrackedByIdAsync(int id)
            {
                return GetByIdAsync(id);
            }

            public Task<bool> NameExistsAsync(string name, int? excludeId)
            {
                return Task.FromResult(Items.Any(e =>
                    string.Equals(e.Name, name, StringComparison.CurrentCultureIgnoreCase)
                    && (excludeId == null || e.Id != excludeId)));
            }

            public void Add(Equipment equipment)
            {
                equipment.Id = Items.Count == 0 ? 1 : Items.Max(e => e.Id) + 1;
                Items.Add(equipment);
            }

            public Task SaveChangesAsync()
            {
                SaveCount++;
                return Task.CompletedTask;
            }
        }
    }
}
