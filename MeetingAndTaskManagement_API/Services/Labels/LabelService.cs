using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Labels;
using MeetingAndTaskManagement_API.Services.System;
using MeetingAndTaskManagement_Contracts.DTO.Labels;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Labels
{
    public class LabelService : ILabelService
    {
        private const string EntityType = "Label";

        private readonly ILabelRepository _labelRepository;
        private readonly IActivityLogService _activityLogService;

        public LabelService(ILabelRepository labelRepository, IActivityLogService activityLogService)
        {
            _labelRepository = labelRepository;
            _activityLogService = activityLogService;
        }

        // FR-TSK-15: ai đăng nhập cũng xem được danh mục để gắn nhãn
        public async Task<List<LabelDTO>> GetAllAsync()
        {
            var labels = await _labelRepository.GetAllAsync();
            return labels.Select(ToDTO).ToList();
        }

        public async Task<LabelDTO> CreateAsync(SaveLabelRequestDTO request)
        {
            await EnsureNameAvailableAsync(request.Name, null);

            var label = new Label { Name = request.Name, Color = NormalizeColor(request.Color) };
            _labelRepository.Add(label);
            await _labelRepository.SaveChangesAsync();
            await _activityLogService.LogCurrentUserAsync(ActivityActions.LabelCreated, EntityType, label.Id, $"Thêm nhãn \"{label.Name}\"");

            return ToDTO(label);
        }

        public async Task<LabelDTO> UpdateAsync(int id, SaveLabelRequestDTO request)
        {
            var label = await _labelRepository.GetTrackedByIdAsync(id)
                ?? throw new AppException(ErrorCodes.NotFound);
            await EnsureNameAvailableAsync(request.Name, id);

            label.Name = request.Name;
            label.Color = NormalizeColor(request.Color);
            await _labelRepository.SaveChangesAsync();
            await _activityLogService.LogCurrentUserAsync(ActivityActions.LabelUpdated, EntityType, id, $"Sửa nhãn \"{label.Name}\"");

            return ToDTO(label);
        }

        // FR-TSK-15: xóa mềm, công việc không còn hiển thị nhãn này và không chọn được nữa
        public async Task DeleteAsync(int id)
        {
            var label = await _labelRepository.GetTrackedByIdAsync(id)
                ?? throw new AppException(ErrorCodes.NotFound);

            label.IsDeleted = true;
            await _labelRepository.SaveChangesAsync();
            await _activityLogService.LogCurrentUserAsync(ActivityActions.LabelDeleted, EntityType, id, $"Xóa nhãn \"{label.Name}\"");
        }

        private async Task EnsureNameAvailableAsync(string name, int? labelId)
        {
            if (await _labelRepository.NameExistsAsync(name, labelId))
            {
                throw new AppException(ErrorCodes.LabelNameExists);
            }
        }

        private static string NormalizeColor(string color) => LabelColors.Normalize(color);

        private static LabelDTO ToDTO(Label label)
        {
            return new LabelDTO { Id = label.Id, Name = label.Name, Color = LabelColors.Normalize(label.Color) };
        }
    }
}
