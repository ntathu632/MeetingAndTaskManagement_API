using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Rooms;
using MeetingAndTaskManagement_API.Services.System;
using MeetingAndTaskManagement_Contracts.DTO.Rooms;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Rooms
{
    public class EquipmentService : IEquipmentService
    {
        private const string EntityType = "Equipment";

        private readonly IEquipmentRepository _equipmentRepository;
        private readonly IActivityLogService _activityLogService;

        public EquipmentService(IEquipmentRepository equipmentRepository, IActivityLogService activityLogService)
        {
            _equipmentRepository = equipmentRepository;
            _activityLogService = activityLogService;
        }

        // FR-ROOM-05: danh mục mặc định chỉ gồm thiết bị đang dùng; includeInactive do controller chỉ cho Admin
        public async Task<List<EquipmentDTO>> GetAllAsync(bool includeInactive)
        {
            var equipment = await _equipmentRepository.GetAllAsync(includeInactive);
            return equipment.Select(ToDTO).ToList();
        }

        public async Task<EquipmentDTO> GetAsync(int id)
        {
            var equipment = await _equipmentRepository.GetByIdAsync(id)
                ?? throw new AppException(ErrorCodes.NotFound);
            return ToDTO(equipment);
        }

        // FR-ROOM-05, BR-ROOM-03
        public async Task<EquipmentDTO> CreateAsync(SaveEquipmentRequestDTO request)
        {
            await EnsureNameAvailableAsync(request.Name, equipmentId: null);

            var equipment = new Equipment { Name = request.Name };
            _equipmentRepository.Add(equipment);
            await _equipmentRepository.SaveChangesAsync();
            await _activityLogService.LogCurrentUserAsync(ActivityActions.EquipmentCreated, EntityType, equipment.Id, $"Thêm thiết bị \"{equipment.Name}\"");

            return ToDTO(equipment);
        }

        // FR-ROOM-05: sửa tên
        public async Task<EquipmentDTO> UpdateAsync(int id, SaveEquipmentRequestDTO request)
        {
            var equipment = await _equipmentRepository.GetTrackedByIdAsync(id)
                ?? throw new AppException(ErrorCodes.NotFound);
            await EnsureNameAvailableAsync(request.Name, equipmentId: id);

            equipment.Name = request.Name;
            await _equipmentRepository.SaveChangesAsync();
            await _activityLogService.LogCurrentUserAsync(ActivityActions.EquipmentUpdated, EntityType, id, $"Sửa thiết bị \"{equipment.Name}\"");

            return ToDTO(equipment);
        }

        // FR-ROOM-05, BR-ROOM-03: ngừng dùng / dùng lại; phòng đã gán thiết bị vẫn giữ nguyên
        public async Task<EquipmentDTO> SetActiveAsync(int id, bool isActive)
        {
            var equipment = await _equipmentRepository.GetTrackedByIdAsync(id)
                ?? throw new AppException(ErrorCodes.NotFound);

            if (equipment.IsActive != isActive)
            {
                equipment.IsActive = isActive;
                await _equipmentRepository.SaveChangesAsync();
                if (!isActive)
                {
                    await _activityLogService.LogCurrentUserAsync(ActivityActions.EquipmentDeactivated, EntityType, id, $"Ngừng dùng thiết bị \"{equipment.Name}\"");
                }
            }

            return ToDTO(equipment);
        }

        private async Task EnsureNameAvailableAsync(string name, int? equipmentId)
        {
            if (await _equipmentRepository.NameExistsAsync(name, equipmentId))
            {
                throw new AppException(ErrorCodes.EquipmentNameExists);
            }
        }

        private static EquipmentDTO ToDTO(Equipment equipment)
        {
            return new EquipmentDTO { Id = equipment.Id, Name = equipment.Name, IsActive = equipment.IsActive };
        }
    }
}
