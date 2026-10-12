using MeetingAndTaskManagement_Contracts.DTO.Labels;

namespace MeetingAndTaskManagement_API.Services.Labels
{
    public interface ILabelService
    {
        Task<List<LabelDTO>> GetAllAsync();
        Task<LabelDTO> CreateAsync(SaveLabelRequestDTO request);
        Task<LabelDTO> UpdateAsync(int id, SaveLabelRequestDTO request);
        Task DeleteAsync(int id);
    }
}
