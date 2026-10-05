using MeetingAndTaskManagement_Contracts.DTO.Auth;

namespace MeetingAndTaskManagement_Web.Navigation
{
    // SRS 9.1: thanh bên theo vai trò, dựng từ GET /auth/me
    public static class MenuBuilder
    {
        public const string AdminRole = "Admin";
        public const string ManagerRole = "Manager";

        public static IReadOnlyList<MenuGroup> Build(CurrentUserDTO user)
        {
            var isAdmin = user.Role == AdminRole;
            // Quyền theo phòng ban đến từ vị trí trưởng phòng, không phải vai trò hệ thống (SRS mục 3B)
            var isDepartmentHead = user.ManagedDepartmentIds.Count > 0;

            var groups = new List<MenuGroup>
            {
                new(null, new List<MenuItem>
                {
                    new("Dashboard", "Home", "Index"),
                    new("Lịch", "Calendar", "Index"),
                    new("Cuộc họp", "Meetings", "Index"),
                    new("Phòng họp", "Rooms", "Index"),
                    new("Dự án", "Projects", "Index"),
                    new("Công việc", "Tasks", "Index"),
                    new("Thông báo", "Notifications", "Index")
                })
            };

            // Báo cáo công việc: trưởng phòng, trưởng dự án (Manager tạo dự án), Admin; trưởng dự án không suy ra được từ /auth/me
            var reports = new List<MenuItem>();
            if (isAdmin || isDepartmentHead || user.Role == ManagerRole)
            {
                reports.Add(new MenuItem("Báo cáo công việc", "Reports", "Tasks"));
            }
            if (isAdmin || isDepartmentHead)
            {
                reports.Add(new MenuItem("Báo cáo cuộc họp", "Reports", "Meetings"));
            }
            if (isAdmin)
            {
                reports.Add(new MenuItem("Báo cáo sử dụng phòng", "Reports", "Rooms"));
            }
            if (reports.Count > 0)
            {
                groups.Add(new MenuGroup("Báo cáo", reports));
            }

            if (isAdmin)
            {
                groups.Add(new MenuGroup("Quản trị", new List<MenuItem>
                {
                    new("Người dùng", "Users", "Index", "Admin"),
                    new("Phòng ban", "Departments", "Index", "Admin"),
                    new("Quản lý phòng họp", "Rooms", "Index", "Admin"),
                    new("Nhãn", "Labels", "Index", "Admin"),
                    new("Thiết bị", "Equipment", "Index", "Admin"),
                    new("Nhật ký hoạt động", "System", "ActivityLogs", "Admin"),
                    new("Cấu hình hệ thống", "System", "Settings", "Admin")
                }));
            }
            return groups;
        }

        public static string RoleDisplayName(string role) => role switch
        {
            AdminRole => "Quản trị viên",
            ManagerRole => "Quản lý",
            "Member" => "Nhân viên",
            _ => role
        };
    }
}
