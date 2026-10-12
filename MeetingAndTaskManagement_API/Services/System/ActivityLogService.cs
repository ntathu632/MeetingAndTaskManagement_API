using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.System;
using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.System;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.System
{
    public class ActivityLogService : IActivityLogService
    {
        // BR-GEN-01: ngày lọc tính theo giờ Việt Nam (UTC+7)
        private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

        private readonly IActivityLogRepository _activityLogRepository;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly TimeProvider _timeProvider;
        private readonly ILogger<ActivityLogService> _logger;

        public ActivityLogService(
            IActivityLogRepository activityLogRepository,
            IHttpContextAccessor httpContextAccessor,
            TimeProvider timeProvider,
            ILogger<ActivityLogService> logger)
        {
            _activityLogRepository = activityLogRepository;
            _httpContextAccessor = httpContextAccessor;
            _timeProvider = timeProvider;
            _logger = logger;
        }

        public async Task LogAsync(string action, int? userId, string? entityType = null, int? entityId = null, string? detail = null, bool isAdminOverride = false)
        {
            try
            {
                _activityLogRepository.Add(new ActivityLog
                {
                    UserId = userId,
                    Action = action,
                    EntityType = entityType,
                    EntityId = entityId,
                    IsAdminOverride = isAdminOverride,
                    Detail = detail,
                    IpAddress = GetIpAddress(),
                    CreatedAt = _timeProvider.GetUtcNow().UtcDateTime
                });
                await _activityLogRepository.SaveChangesAsync();
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Không ghi được nhật ký hoạt động {Action}", action);
            }
        }

        public Task LogCurrentUserAsync(string action, string? entityType = null, int? entityId = null, string? detail = null, bool isAdminOverride = false)
        {
            var value = _httpContextAccessor.HttpContext?.User.FindFirstValue(JwtRegisteredClaimNames.Sub);
            int? userId = int.TryParse(value, out var id) ? id : null;
            return LogAsync(action, userId, entityType, entityId, detail, isAdminOverride);
        }

        public async Task<PagedResultDTO<ActivityLogDTO>> GetListAsync(ActivityLogQueryDTO query)
        {
            var page = query.Page < 1 ? 1 : query.Page;
            var pageSize = query.PageSize < 1 ? ActivityLogQueryDTO.DefaultPageSize : Math.Min(query.PageSize, ActivityLogQueryDTO.MaxPageSize);

            if (!string.IsNullOrEmpty(query.Action) && !ActivityActions.All.Contains(query.Action))
            {
                throw new AppException(ErrorCodes.ValidationError, "Hành động không hợp lệ");
            }
            if (query.From != null && query.To != null && query.To < query.From)
            {
                throw new AppException(ErrorCodes.ValidationError, "Ngày kết thúc không được trước ngày bắt đầu");
            }

            var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
            if (search != null && search.Length > 100)
            {
                throw new AppException(ErrorCodes.ValidationError, "Từ khóa tìm kiếm tối đa 100 ký tự");
            }

            var criteria = new ActivityLogSearchCriteria(
                query.UserId,
                query.Action,
                query.AdminOverride,
                query.From == null ? null : ToUtc(query.From.Value),
                query.To == null ? null : ToUtc(query.To.Value.AddDays(1)),
                page,
                pageSize,
                search,
                query.DepartmentId);

            var (items, totalItems) = await _activityLogRepository.SearchAsync(criteria);
            return new PagedResultDTO<ActivityLogDTO>
            {
                Items = items.Select(ToDTO).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                TotalPages = (int)Math.Ceiling(totalItems / (double)pageSize)
            };
        }

        public async Task<List<ActivityLogDailyDTO>> GetDailyAsync(int days)
        {
            days = Math.Clamp(days, 1, 31);
            var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime.Add(VietnamOffset));
            var first = today.AddDays(-(days - 1));
            var counts = (await _activityLogRepository.GetDailyCountsAsync(ToUtc(first), ToUtc(today.AddDays(1))))
                .ToDictionary(c => DateOnly.FromDateTime(c.Day));

            return Enumerable.Range(0, days).Select(offset =>
            {
                var date = first.AddDays(offset);
                counts.TryGetValue(date, out var count);
                return new ActivityLogDailyDTO { Date = date, Total = count?.Total ?? 0, Logins = count?.Logins ?? 0, LoginsFailed = count?.LoginsFailed ?? 0 };
            }).ToList();
        }

        public async Task<PagedResultDTO<ActivityLogUserSummaryDTO>> GetUserSummariesAsync(int page, int pageSize)
        {
            page = page < 1 ? 1 : page;
            pageSize = pageSize < 1 ? ActivityLogQueryDTO.DefaultPageSize : Math.Min(pageSize, ActivityLogQueryDTO.MaxPageSize);

            var (items, totalItems) = await _activityLogRepository.GetUserSummariesAsync(page, pageSize);
            return new PagedResultDTO<ActivityLogUserSummaryDTO>
            {
                Items = items.Select(s => new ActivityLogUserSummaryDTO
                {
                    UserId = s.User.Id,
                    FullName = DisplayName(s.User),
                    Position = s.User.Position,
                    DepartmentName = s.DepartmentName,
                    IsActive = s.User.IsActive,
                    TotalActions = s.TotalActions,
                    LastAction = s.LastAction,
                    LastActionAt = s.LastActionAt
                }).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                TotalPages = (int)Math.Ceiling(totalItems / (double)pageSize)
            };
        }

        private string? GetIpAddress()
        {
            var address = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress;
            if (address == null)
            {
                return null;
            }

            return (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString();
        }

        // Nửa đêm giờ Việt Nam của ngày đó, đổi sang UTC
        private static DateTime ToUtc(DateOnly date)
        {
            return DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue) - VietnamOffset, DateTimeKind.Utc);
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

        private static ActivityLogDTO ToDTO(ActivityLog log)
        {
            return new ActivityLogDTO
            {
                Id = log.Id,
                UserId = log.UserId,
                UserName = log.User == null ? null : DisplayName(log.User),
                UserDepartment = log.User == null || log.User.IsAnonymized ? null : log.User.Department?.Name,
                Action = log.Action,
                EntityType = log.EntityType,
                EntityId = log.EntityId,
                IsAdminOverride = log.IsAdminOverride,
                Detail = log.Detail,
                IpAddress = log.IpAddress,
                CreatedAt = log.CreatedAt
            };
        }
    }
}
