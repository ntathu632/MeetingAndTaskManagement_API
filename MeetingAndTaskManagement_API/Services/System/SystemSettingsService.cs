using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.System;
using MeetingAndTaskManagement_Contracts.DTO.System;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Services.System
{
    public class SystemSettingsService : ISystemSettingsService
    {
        private const string EntityType = "SystemSettings";

        private readonly ISystemSettingRepository _settingRepository;
        private readonly IActivityLogService _activityLogService;
        private readonly TimeProvider _timeProvider;

        public SystemSettingsService(ISystemSettingRepository settingRepository, IActivityLogService activityLogService, TimeProvider timeProvider)
        {
            _settingRepository = settingRepository;
            _activityLogService = activityLogService;
            _timeProvider = timeProvider;
        }

        // FR-SYS-02
        public async Task<SystemSettingsDTO> GetAsync()
        {
            var values = (await _settingRepository.GetAllAsync()).ToDictionary(s => s.Key, s => s.Value);
            return FromValues(values);
        }

        // FR-SYS-02, BR-SYS-01: ghi nhật ký SETTINGS_UPDATED kèm giá trị mới (không có dữ liệu nhạy cảm)
        public async Task<SystemSettingsDTO> UpdateAsync(SystemSettingsDTO request, int adminId)
        {
            var days = request.WorkingDays.Distinct().OrderBy(d => d).ToList();
            var newValues = new Dictionary<string, string>
            {
                [SystemSettingKeys.WorkdayStart] = request.WorkdayStart,
                [SystemSettingKeys.WorkdayEnd] = request.WorkdayEnd,
                [SystemSettingKeys.WorkingDays] = string.Join(",", days),
                [SystemSettingKeys.DefaultReminderMinutes] = request.DefaultReminderMinutes.ToString()
            };

            var existing = (await _settingRepository.GetAllTrackedAsync()).ToDictionary(s => s.Key);
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var changed = new List<string>();
            foreach (var (key, value) in newValues)
            {
                if (!existing.TryGetValue(key, out var setting))
                {
                    _settingRepository.Add(new SystemSetting { Key = key, Value = value, UpdatedAt = now, UpdatedBy = adminId });
                    changed.Add(key);
                }
                else if (setting.Value != value)
                {
                    setting.Value = value;
                    setting.UpdatedAt = now;
                    setting.UpdatedBy = adminId;
                    changed.Add(key);
                }
            }

            if (changed.Count > 0)
            {
                await _settingRepository.SaveChangesAsync();
                await _activityLogService.LogAsync(ActivityActions.SettingsUpdated, adminId, EntityType, null,
                    $"Đổi cấu hình: {string.Join(", ", changed)}");
            }

            return FromValues(newValues);
        }

        private static SystemSettingsDTO FromValues(IReadOnlyDictionary<string, string> values)
        {
            var defaults = new SystemSettingsDTO();
            return new SystemSettingsDTO
            {
                WorkdayStart = ReadTime(values, SystemSettingKeys.WorkdayStart, defaults.WorkdayStart),
                WorkdayEnd = ReadTime(values, SystemSettingKeys.WorkdayEnd, defaults.WorkdayEnd),
                WorkingDays = ReadDays(values, defaults.WorkingDays),
                DefaultReminderMinutes = values.TryGetValue(SystemSettingKeys.DefaultReminderMinutes, out var minutes)
                    && int.TryParse(minutes, out var parsed) && SystemSettingsDTO.ReminderChoices.Contains(parsed)
                    ? parsed
                    : defaults.DefaultReminderMinutes
            };
        }

        private static string ReadTime(IReadOnlyDictionary<string, string> values, string key, string fallback)
        {
            return values.TryGetValue(key, out var value) && TimeOnly.TryParseExact(value, "HH:mm", out _) ? value : fallback;
        }

        private static List<int> ReadDays(IReadOnlyDictionary<string, string> values, List<int> fallback)
        {
            if (!values.TryGetValue(SystemSettingKeys.WorkingDays, out var value))
            {
                return fallback;
            }

            var days = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(d => int.TryParse(d, out var n) && n is >= 1 and <= 7 ? n : 0)
                .ToList();
            return days.Count > 0 && days.All(d => d != 0) ? days : fallback;
        }
    }
}
