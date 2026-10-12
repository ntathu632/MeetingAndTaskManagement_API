using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Tasks;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Web.Models.Tasks;
using MeetingAndTaskManagement_Web.ApiClients;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_Web.Controllers
{
    // SRS 9.3: dữ liệu cho _UserPicker (tìm người, danh sách phòng ban)
    public class PickerAjaxController : Controller
    {
        private const int ResultCount = 10;

        private readonly ApiClient _apiClient;

        public PickerAjaxController(ApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        [HttpGet("/ajax/users/search")]
        public async Task<IActionResult> SearchUsers(string? keyword)
        {
            var query = new Dictionary<string, string?>
            {
                ["keyword"] = keyword?.Trim(),
                ["pageSize"] = ResultCount.ToString()
            };
            var url = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString("users",
                query.Where(p => !string.IsNullOrWhiteSpace(p.Value)).ToDictionary(p => p.Key, p => p.Value));
            var result = await _apiClient.GetAsync<PagedResultDTO<UserDTO>>(url);

            return Json(result.Items.Select(u => new
            {
                id = u.Id,
                fullName = u.FullName,
                detail = string.Join(" · ", new[] { u.Position, u.DepartmentName, u.Email }.Where(s => !string.IsNullOrWhiteSpace(s)))
            }));
        }

        // Tìm công việc để liên kết vào cuộc họp (SRS 9.3 /ajax/tasks/search): công việc của tôi và công việc tôi giao
        [HttpGet("/ajax/tasks/search")]
        public async Task<IActionResult> SearchTasks(string? keyword)
        {
            var text = keyword?.Trim();
            if (string.IsNullOrEmpty(text) || text.Length < 2)
            {
                return Json(Array.Empty<object>());
            }

            var found = new List<TaskListItemDTO>();
            foreach (var scope in new[] { TaskListScope.Mine, TaskListScope.Assigned })
            {
                var url = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString("tasks",
                    new Dictionary<string, string?> { ["scope"] = scope.ToString(), ["keyword"] = text, ["pageSize"] = ResultCount.ToString() });
                var page = await _apiClient.GetAsync<PagedResultDTO<TaskListItemDTO>>(url);
                found.AddRange(page.Items);
            }

            return Json(found.GroupBy(t => t.Id).Select(g => g.First()).Take(ResultCount).Select(t => new
            {
                id = t.Id,
                fullName = t.Title,
                detail = $"Phụ trách: {t.Assignee.FullName} · Hạn: {TaskLabels.Date(t.DueDate)}"
            }));
        }

        // Cây phòng ban dàn phẳng, cấp con thụt vào bằng tiền tố để dễ chọn
        [HttpGet("/ajax/departments")]
        public async Task<IActionResult> Departments()
        {
            var tree = await _apiClient.GetAsync<List<DepartmentTreeNodeDTO>>("departments");
            var items = new List<object>();
            void Flatten(IEnumerable<DepartmentTreeNodeDTO> nodes, string prefix)
            {
                foreach (var node in nodes)
                {
                    items.Add(new { id = node.Id, fullName = prefix + node.Name, detail = node.Code });
                    Flatten(node.Children, prefix + "— ");
                }
            }
            Flatten(tree, string.Empty);
            return Json(items);
        }
    }
}
