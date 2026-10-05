using MeetingAndTaskManagement_Contracts.DTO.Users;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MeetingAndTaskManagement_Web.Areas.Admin.Models
{
    public static class DepartmentSelectList
    {
        // Duyệt cây phòng ban thành danh sách phẳng, mỗi cấp thêm một dấu gạch đầu dòng.
        // excludeId: bỏ phòng ban này và toàn bộ con cháu của nó (khi chọn phòng ban cha lúc sửa)
        public static List<SelectListItem> FromTree(List<DepartmentTreeNodeDTO> tree, int? excludeId = null)
        {
            var options = new List<SelectListItem>();
            Flatten(tree, 0, excludeId, options);
            return options;
        }

        private static void Flatten(List<DepartmentTreeNodeDTO> nodes, int level, int? excludeId, List<SelectListItem> options)
        {
            foreach (var node in nodes)
            {
                if (node.Id == excludeId)
                {
                    continue;
                }
                options.Add(new SelectListItem($"{new string('–', level)} {node.Name} ({node.Code})".TrimStart(), node.Id.ToString()));
                Flatten(node.Children, level + 1, excludeId, options);
            }
        }
    }
}
