using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace MeetingAndTaskManagement_Web.Navigation
{
    // Kiểm tra action đã tồn tại chưa: Url.Action vẫn tạo link cho trang chưa làm nên không dùng được
    public class PageAvailability
    {
        private readonly IActionDescriptorCollectionProvider _actions;

        public PageAvailability(IActionDescriptorCollectionProvider actions)
        {
            _actions = actions;
        }

        public bool Exists(string controller, string action, string? area = null)
        {
            return _actions.ActionDescriptors.Items.Any(descriptor =>
                Matches(descriptor.RouteValues, "controller", controller)
                && Matches(descriptor.RouteValues, "action", action)
                && Matches(descriptor.RouteValues, "area", area));
        }

        private static bool Matches(IDictionary<string, string?> routeValues, string key, string? expected)
        {
            routeValues.TryGetValue(key, out var actual);
            return string.Equals(actual ?? string.Empty, expected ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }
    }
}
