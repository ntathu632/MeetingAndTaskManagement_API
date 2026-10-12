using MeetingAndTaskManagement_Contracts.DTO.System;

namespace MeetingAndTaskManagement_API.Services.System
{
    public interface ISystemSettingsService
    {
        // Giá trị chưa có trong CSDL hoặc không đọc được thì dùng mặc định (08:00–17:00, thứ Hai–thứ Sáu, nhắc 15 phút)
        Task<SystemSettingsDTO> GetAsync();
        Task<SystemSettingsDTO> UpdateAsync(SystemSettingsDTO request, int adminId);
    }
}
