using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Data.Seed
{
    // BR-SYS-02, FR-SYS-03: mỗi phần chỉ tạo khi chưa có nên chạy lại nhiều lần không bị trùng
    public static class DbInitializer
    {
        // Mặc định cho máy phát triển; máy chủ thật đặt Seed:AdminEmail và Seed:AdminPassword trong cấu hình (NFR-SEC-09, BR-SYS-02)
        private const string DefaultAdminEmail = "admin@mtms.local";
        private const string DevelopmentAdminPassword = "Quantrihethong2026";
        private const string AdminFullName = "Quản trị viên";

        private const string TechnicalDepartmentCode = "KT";
        internal const string DemoPassword = "Lichhopmoituan2026";

        public static async Task InitializeAsync(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>();

            await context.Database.MigrateAsync();

            await SeedRolesAsync(roleManager);
            var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
            var admin = await SeedAdminAsync(userManager, configuration, scope.ServiceProvider.GetRequiredService<IHostEnvironment>());
            await SeedSystemSettingsAsync(context, admin.Id);

            // Seed:DemoData = false khi chạy thật: chỉ tạo vai trò, tài khoản Admin và cấu hình hệ thống; phòng ban, phòng họp, người dùng do Admin tạo. Mặc định vẫn tạo dữ liệu mẫu
            if (!configuration.GetValue("Seed:DemoData", true))
            {
                return;
            }

            await SeedDepartmentsAsync(context, admin.Id);
            await SeedEquipmentAsync(context, admin.Id);
            await SeedRoomsAsync(context, admin.Id);
            await SeedRoomImagesAsync(context);
            await SeedDemoUsersAsync(context, userManager, admin.Id);
            await SeedDemoStaffAsync(context, userManager, admin.Id);
            await SeedDemoProjectsAsync(context, admin.Id);
            await SeedDemoTasksAsync(context);
            await SeedDemoChecklistsAsync(context);
            await SeedDemoWatchersAsync(context);
            await SeedDemoLabelsAsync(context, admin.Id);
            await SeedDemoCommentsAsync(context);
            await DemoMeetingSeed.SeedAsync(context, userManager, admin.Id);
            await SeedDemoDepartmentHeadsAsync(context);
        }

        // BR-SYS-02: cấu hình mặc định (giờ làm việc, ngày làm việc, thời gian nhắc họp); chỉ tạo khi bảng còn trống
        private static async Task SeedSystemSettingsAsync(AppDbContext context, int adminId)
        {
            if (await context.SystemSettings.AnyAsync())
            {
                return;
            }

            var now = DateTime.UtcNow;
            (string Key, string Value)[] defaults =
            [
                (SystemSettingKeys.WorkdayStart, "08:00"),
                (SystemSettingKeys.WorkdayEnd, "17:00"),
                (SystemSettingKeys.WorkingDays, "1,2,3,4,5"),
                (SystemSettingKeys.DefaultReminderMinutes, "15")
            ];
            context.SystemSettings.AddRange(defaults.Select(d => new SystemSetting { Key = d.Key, Value = d.Value, UpdatedAt = now, UpdatedBy = adminId }));
            await context.SaveChangesAsync();
        }

        // BR-USR-02: trưởng phòng demo theo chức danh; chỉ gán khi chưa phòng ban nào có trưởng phòng
        private static async Task SeedDemoDepartmentHeadsAsync(AppDbContext context)
        {
            if (await context.Departments.AnyAsync(d => d.ManagerId != null))
            {
                return;
            }

            (string DepartmentCode, string Email)[] heads =
            [
                ("BGD", "hung.dang@mtms.local"),
                ("KT", "khoa.tran@mtms.local"),
                ("KD", "trang.hoang@mtms.local")
            ];
            var users = await context.Users.ToDictionaryAsync(u => u.Email!, u => u.Id);
            var departments = await context.Departments.ToDictionaryAsync(d => d.Code);
            foreach (var (code, email) in heads)
            {
                if (departments.TryGetValue(code, out var department) && users.TryGetValue(email, out var userId))
                {
                    department.ManagerId = userId;
                }
            }
            await context.SaveChangesAsync();
        }

        private static async Task SeedRolesAsync(RoleManager<AppRole> roleManager)
        {
            foreach (var roleName in Enum.GetNames<Role>())
            {
                if (!await roleManager.RoleExistsAsync(roleName))
                {
                    EnsureSucceeded(await roleManager.CreateAsync(new AppRole { Name = roleName }));
                }
            }
        }

        private static async Task<AppUser> SeedAdminAsync(UserManager<AppUser> userManager, IConfiguration configuration, IHostEnvironment environment)
        {
            var adminEmail = configuration["Seed:AdminEmail"] ?? DefaultAdminEmail;
            var admin = await userManager.FindByEmailAsync(adminEmail);
            if (admin != null)
            {
                // Mỗi lần khởi động mở khóa tài khoản Admin nếu bị khóa do nhập sai mật khẩu nhiều lần
                if (await userManager.IsLockedOutAsync(admin) || admin.AccessFailedCount > 0)
                {
                    EnsureSucceeded(await userManager.SetLockoutEndDateAsync(admin, null));
                    EnsureSucceeded(await userManager.ResetAccessFailedCountAsync(admin));
                }
                return admin;
            }

            // Ngoài môi trường phát triển bắt buộc phải cấu hình mật khẩu Admin, không dùng mật khẩu ghi trong mã
            var adminPassword = configuration["Seed:AdminPassword"];
            if (string.IsNullOrWhiteSpace(adminPassword))
            {
                if (!environment.IsDevelopment())
                {
                    throw new InvalidOperationException("Chưa cấu hình Seed:AdminPassword: cần đặt mật khẩu cho tài khoản Admin đầu tiên trong cấu hình máy chủ.");
                }
                adminPassword = DevelopmentAdminPassword;
            }

            admin = new AppUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FullName = AdminFullName,
                MustChangePassword = false
            };
            EnsureSucceeded(await userManager.CreateAsync(admin, adminPassword));
            EnsureSucceeded(await userManager.AddToRoleAsync(admin, nameof(Role.Admin)));
            return admin;
        }

        private static async Task SeedDepartmentsAsync(AppDbContext context, int adminId)
        {
            if (await context.Departments.AnyAsync())
            {
                return;
            }

            context.Departments.AddRange(
                new Department { Code = "BGD", Name = "Ban Giám đốc", CreatedBy = adminId },
                new Department { Code = TechnicalDepartmentCode, Name = "Phòng Kỹ thuật", CreatedBy = adminId },
                new Department { Code = "KD", Name = "Phòng Kinh doanh", CreatedBy = adminId });
            await context.SaveChangesAsync();
        }

        // BR-ROOM-03: danh mục thiết bị khởi tạo
        private static async Task SeedEquipmentAsync(AppDbContext context, int adminId)
        {
            if (await context.Equipment.AnyAsync())
            {
                return;
            }

            string[] names = ["Máy chiếu", "TV", "Loa", "Bảng viết", "Thiết bị họp trực tuyến"];
            context.Equipment.AddRange(names.Select(name => new Equipment { Name = name, CreatedBy = adminId }));
            await context.SaveChangesAsync();
        }

        // BR-SYS-02: ảnh phòng demo (tệp nằm trong images/rooms của ứng dụng Web). Chỉ điền cho phòng chưa có ảnh nên máy đã có sẵn phòng vẫn nhận đủ
        private static async Task SeedRoomImagesAsync(AppDbContext context)
        {
            var imageByRoom = new Dictionary<string, string>
            {
                ["Phòng S1"] = "meeting-room-round-table.webp",
                ["Phòng S2"] = "meeting-room-oval-table.webp",
                ["Phòng S3"] = "meeting-room-round-table.webp",
                ["Phòng M1"] = "meeting-room-rect-table.webp",
                ["Phòng M2"] = "meeting-room-oval-table.webp",
                ["Phòng L1"] = "meeting-room-long-table.webp",
                ["Phòng L2"] = "meeting-room-long-table.webp",
                ["Phòng XL"] = "meeting-room-long-table.webp"
            };

            var rooms = await context.Rooms.Where(r => r.ImageFile == null && imageByRoom.Keys.Contains(r.Name)).ToListAsync();
            foreach (var room in rooms)
            {
                room.ImageFile = imageByRoom[room.Name];
            }
            if (rooms.Count > 0)
            {
                await context.SaveChangesAsync();
            }
        }

        // BR-SYS-02: phòng họp demo, tên theo cỡ S/M/L/XL
        private static async Task SeedRoomsAsync(AppDbContext context, int adminId)
        {
            if (await context.Rooms.AnyAsync())
            {
                return;
            }

            var equipment = await context.Equipment.ToDictionaryAsync(e => e.Name, e => e.Id);
            Room Create(string name, string location, int capacity, params string[] equipmentNames) => new()
            {
                Name = name,
                Location = location,
                Capacity = capacity,
                CreatedBy = adminId,
                RoomEquipments = equipmentNames.Select(n => new RoomEquipment { EquipmentId = equipment[n] }).ToList()
            };

            context.Rooms.AddRange(
                Create("Phòng S1", "Tầng trệt", 6, "TV"),
                Create("Phòng S2", "Tầng trệt", 6, "TV", "Bảng viết"),
                Create("Phòng S3", "Tầng trệt", 6, "TV", "Bảng viết"),
                Create("Phòng M1", "Tầng 1", 15, "Máy chiếu", "Bảng viết", "Thiết bị họp trực tuyến"),
                Create("Phòng M2", "Tầng 1", 15, "Máy chiếu", "Bảng viết", "Thiết bị họp trực tuyến"),
                Create("Phòng L1", "Tầng 2", 30, "Máy chiếu", "Loa", "Bảng viết", "Thiết bị họp trực tuyến"),
                Create("Phòng L2", "Tầng 2", 30, "Máy chiếu", "Loa", "Bảng viết", "Thiết bị họp trực tuyến"),
                Create("Phòng XL", "Tầng trệt", 60, "Máy chiếu", "Loa", "Thiết bị họp trực tuyến"));
            await context.SaveChangesAsync();
        }

        private static async Task SeedDemoUsersAsync(AppDbContext context, UserManager<AppUser> userManager, int adminId)
        {
            var technicalDepartment = await context.Departments.SingleAsync(d => d.Code == TechnicalDepartmentCode);

            await SeedUserAsync(userManager, new AppUser
            {
                UserName = "ndtthu@gmail.com",
                Email = "ndtthu@gmail.com",
                FullName = "Anh Thư",
                DepartmentId = technicalDepartment.Id,
                MustChangePassword = false,
                CreatedBy = adminId
            }, "Lichhopmoituan2026", Role.Manager);
        }

        // BR-SYS-02: nhân viên demo ở các phòng ban, dùng làm thành viên dự án và người tham dự
        private static async Task SeedDemoStaffAsync(AppDbContext context, UserManager<AppUser> userManager, int adminId)
        {
            var departments = await context.Departments.ToDictionaryAsync(d => d.Code, d => d.Id);

            (string Email, string FullName, string Position, string DepartmentCode, string Phone, Role Role)[] staff =
            [
                ("hung.dang@mtms.local", "Đặng Văn Hùng", "Giám đốc điều hành", "BGD", "0903412765", Role.Manager),
                ("khoa.tran@mtms.local", "Trần Minh Khoa", "Trưởng nhóm phát triển phần mềm", TechnicalDepartmentCode, "0918265904", Role.Manager),
                ("nhung.le@mtms.local", "Lê Thị Hồng Nhung", "Kỹ sư phần mềm", TechnicalDepartmentCode, "0935718046", Role.Member),
                ("bao.pham@mtms.local", "Phạm Quốc Bảo", "Chuyên viên kinh doanh", "KD", "0977304518", Role.Member),
                ("ha.vo@mtms.local", "Võ Thị Ngọc Hà", "Chuyên viên chăm sóc khách hàng", "KD", "0946820137", Role.Member)
            ];

            foreach (var person in staff)
            {
                await SeedUserAsync(userManager, new AppUser
                {
                    UserName = person.Email,
                    Email = person.Email,
                    FullName = person.FullName,
                    Position = person.Position,
                    PhoneNumber = person.Phone,
                    DepartmentId = departments[person.DepartmentCode],
                    MustChangePassword = false,
                    CreatedBy = adminId
                }, DemoPassword, person.Role);
            }
        }

        // BR-SYS-02: 2 dự án demo, chỉ tạo khi chưa có dự án nào
        private static async Task SeedDemoProjectsAsync(AppDbContext context, int adminId)
        {
            if (await context.Projects.AnyAsync())
            {
                return;
            }

            var users = await context.Users.ToDictionaryAsync(u => u.Email!, u => u.Id);
            var now = DateTime.UtcNow;
            Project Create(string name, string description, DateOnly start, DateOnly end, ProjectStatus status, string leadEmail, params string[] memberEmails)
            {
                var project = new Project
                {
                    Name = name,
                    Description = description,
                    StartDate = start,
                    EndDate = end,
                    Status = status,
                    OwnerId = users[leadEmail],
                    CreatedBy = users[leadEmail]
                };
                project.Members.Add(new ProjectMember { UserId = users[leadEmail], ProjectRole = ProjectRole.Lead, JoinedAt = now });
                foreach (var email in memberEmails)
                {
                    project.Members.Add(new ProjectMember { UserId = users[email], ProjectRole = ProjectRole.Member, JoinedAt = now });
                }
                return project;
            }

            context.Projects.AddRange(
                Create("Xây dựng cổng thông tin nội bộ",
                    "Cổng thông tin dành cho nhân viên: thông báo, tài liệu và lịch làm việc chung của công ty.",
                    new DateOnly(2026, 10, 1), new DateOnly(2026, 12, 31), ProjectStatus.Active,
                    "khoa.tran@mtms.local", "nhung.le@mtms.local", "bao.pham@mtms.local", "ndtthu@gmail.com"),
                Create("Chăm sóc khách hàng cuối năm 2026",
                    "Kế hoạch chăm sóc và tri ân khách hàng thân thiết trong quý IV năm 2026 và đầu năm 2027.",
                    new DateOnly(2026, 11, 1), new DateOnly(2027, 1, 15), ProjectStatus.Planning,
                    "hung.dang@mtms.local", "bao.pham@mtms.local", "ha.vo@mtms.local"));
            await context.SaveChangesAsync();
        }

        // BR-SYS-02: công việc demo của hai dự án và vài việc không thuộc dự án; chỉ tạo khi chưa có công việc nào
        private static async Task SeedDemoTasksAsync(AppDbContext context)
        {
            if (await context.Tasks.AnyAsync())
            {
                return;
            }

            var users = await context.Users.ToDictionaryAsync(u => u.Email!, u => u.Id);
            var projects = await context.Projects.ToDictionaryAsync(p => p.Name, p => p.Id);
            var portalProject = projects["Xây dựng cổng thông tin nội bộ"];
            var careProject = projects["Chăm sóc khách hàng cuối năm 2026"];
            var now = DateTime.UtcNow;

            WorkTask Create(string title, string assignerEmail, string assigneeEmail, int? projectId, WorkTaskStatus status, TaskPriority priority,
                DateOnly? dueDate, byte progress = 0, bool requireApproval = false, string? cancelReason = null) => new()
            {
                Title = title,
                AssignerId = users[assignerEmail],
                AssigneeId = users[assigneeEmail],
                CreatedBy = users[assignerEmail],
                ProjectId = projectId,
                Status = status,
                Priority = priority,
                DueDate = dueDate,
                Progress = status == WorkTaskStatus.Done ? (byte)100 : progress,
                RequireApproval = requireApproval,
                CompletedAt = status == WorkTaskStatus.Done ? now.AddDays(-2) : null,
                CancelReason = cancelReason
            };

            var tasks = new[]
            {
                Create("Khảo sát nhu cầu của các phòng ban", "khoa.tran@mtms.local", "bao.pham@mtms.local", portalProject, WorkTaskStatus.Done, TaskPriority.High, new DateOnly(2026, 10, 9)),
                Create("Thiết kế giao diện trang chủ cổng thông tin", "khoa.tran@mtms.local", "nhung.le@mtms.local", portalProject, WorkTaskStatus.InProgress, TaskPriority.High, new DateOnly(2026, 10, 16), progress: 60),
                Create("Xây dựng chức năng đăng nhập một lần", "khoa.tran@mtms.local", "nhung.le@mtms.local", portalProject, WorkTaskStatus.Review, TaskPriority.Urgent, new DateOnly(2026, 10, 20), progress: 80, requireApproval: true),
                Create("Viết tài liệu hướng dẫn sử dụng", "khoa.tran@mtms.local", "ndtthu@gmail.com", portalProject, WorkTaskStatus.Todo, TaskPriority.Low, new DateOnly(2026, 10, 30)),
                Create("Kiểm thử hiệu năng trang chủ", "khoa.tran@mtms.local", "nhung.le@mtms.local", portalProject, WorkTaskStatus.Todo, TaskPriority.Medium, null),
                Create("Chuẩn bị dữ liệu nhập ban đầu", "khoa.tran@mtms.local", "bao.pham@mtms.local", portalProject, WorkTaskStatus.InProgress, TaskPriority.Medium, new DateOnly(2026, 10, 8), progress: 30),
                Create("Lập danh sách khách hàng thân thiết", "hung.dang@mtms.local", "ha.vo@mtms.local", careProject, WorkTaskStatus.InProgress, TaskPriority.Medium, new DateOnly(2026, 11, 5), progress: 40),
                Create("Thiết kế quà tặng tri ân", "hung.dang@mtms.local", "bao.pham@mtms.local", careProject, WorkTaskStatus.Todo, TaskPriority.High, new DateOnly(2026, 11, 20)),
                Create("Soạn thư cảm ơn gửi khách hàng", "hung.dang@mtms.local", "ha.vo@mtms.local", careProject, WorkTaskStatus.Todo, TaskPriority.Low, new DateOnly(2026, 11, 25)),
                Create("Cập nhật bảng giá dịch vụ quý IV", "ha.vo@mtms.local", "bao.pham@mtms.local", null, WorkTaskStatus.Todo, TaskPriority.Medium, new DateOnly(2026, 10, 14)),
                Create("Sao lưu dữ liệu máy chủ hằng tuần", "khoa.tran@mtms.local", "nhung.le@mtms.local", null, WorkTaskStatus.InProgress, TaskPriority.Urgent, new DateOnly(2026, 10, 13), progress: 20),
                Create("Rà soát tiến độ cùng phòng Kinh doanh", "khoa.tran@mtms.local", "ndtthu@gmail.com", null, WorkTaskStatus.Cancelled, TaskPriority.Medium, null, cancelReason: "Hoãn sang tuần sau")
            };
            context.Tasks.AddRange(tasks);
            await context.SaveChangesAsync();

            // SortOrder mặc định bằng Id (SRS 7.3 bảng 17)
            foreach (var task in tasks)
            {
                task.SortOrder = task.Id;
            }
            await context.SaveChangesAsync();
        }

        // BR-SYS-02: checklist demo của vài công việc đang làm; chỉ tạo khi chưa có mục checklist nào
        private static async Task SeedDemoChecklistsAsync(AppDbContext context)
        {
            if (await context.ChecklistItems.AnyAsync())
            {
                return;
            }

            // Tiêu đề công việc không bắt buộc duy nhất nên lấy công việc tạo sớm nhất của mỗi tiêu đề
            var tasks = (await context.Tasks.OrderBy(t => t.Id).ToListAsync())
                .GroupBy(t => t.Title)
                .ToDictionary(g => g.Key, g => g.First());
            (string TaskTitle, (string Content, bool IsDone)[] Items)[] checklists =
            [
                ("Thiết kế giao diện trang chủ cổng thông tin",
                [
                    ("Phác thảo bố cục trang chủ", true),
                    ("Chọn bảng màu và phông chữ theo nhận diện công ty", true),
                    ("Dựng giao diện bản máy tính", true),
                    ("Dựng giao diện bản điện thoại", false),
                    ("Lấy ý kiến góp ý của các phòng ban", false)
                ]),
                ("Chuẩn bị dữ liệu nhập ban đầu",
                [
                    ("Thu thập danh sách nhân viên từ phòng Hành chính", true),
                    ("Chuẩn hóa mã phòng ban", false),
                    ("Nhập thử 20 hồ sơ đầu tiên", false)
                ]),
                ("Lập danh sách khách hàng thân thiết",
                [
                    ("Trích xuất doanh thu theo khách hàng năm 2026", true),
                    ("Lọc khách hàng mua từ 3 lần trở lên", true),
                    ("Xác nhận lại thông tin liên hệ", false),
                    ("Trình giám đốc duyệt danh sách", false)
                ])
            ];

            foreach (var (taskTitle, items) in checklists)
            {
                // Máy đã đổi tên hoặc xóa công việc demo thì bỏ qua checklist của công việc đó
                if (!tasks.TryGetValue(taskTitle, out var task))
                {
                    continue;
                }

                for (var index = 0; index < items.Length; index++)
                {
                    context.ChecklistItems.Add(new ChecklistItem
                    {
                        TaskId = task.Id,
                        Content = items[index].Content,
                        IsDone = items[index].IsDone,
                        SortOrder = index + 1,
                        CreatedBy = task.AssigneeId
                    });
                }
            }
            await context.SaveChangesAsync();
        }

        // BR-SYS-02: nhãn công việc mẫu và vài lần gắn nhãn; chỉ tạo khi chưa có nhãn nào (kể cả nhãn đã xóa mềm)
        private static async Task SeedDemoLabelsAsync(AppDbContext context, int adminId)
        {
            if (await context.Labels.IgnoreQueryFilters().AnyAsync())
            {
                return;
            }

            var labels = new[]
            {
                new Label { Name = "Gấp", Color = "#D6AC76", CreatedBy = adminId },
                new Label { Name = "Giao diện", Color = "#7198B8", CreatedBy = adminId },
                new Label { Name = "Máy chủ", Color = "#79573F", CreatedBy = adminId },
                new Label { Name = "Khách hàng", Color = "#90A991", CreatedBy = adminId }
            };
            context.Labels.AddRange(labels);
            await context.SaveChangesAsync();

            var byName = labels.ToDictionary(l => l.Name, l => l.Id);
            var tasks = (await context.Tasks.OrderBy(t => t.Id).ToListAsync())
                .GroupBy(t => t.Title)
                .ToDictionary(g => g.Key, g => g.First());

            (string TaskTitle, string Label)[] links =
            [
                ("Xây dựng chức năng đăng nhập một lần", "Máy chủ"),
                ("Xây dựng chức năng đăng nhập một lần", "Gấp"),
                ("Thiết kế giao diện trang chủ cổng thông tin", "Giao diện"),
                ("Lập danh sách khách hàng thân thiết", "Khách hàng"),
                ("Thiết kế quà tặng tri ân", "Khách hàng")
            ];
            foreach (var (taskTitle, label) in links)
            {
                if (tasks.TryGetValue(taskTitle, out var task))
                {
                    context.TaskLabels.Add(new TaskLabel { TaskId = task.Id, LabelId = byName[label] });
                }
            }
            await context.SaveChangesAsync();
        }

        // BR-SYS-02: người theo dõi demo; chỉ tạo khi chưa có người theo dõi nào
        private static async Task SeedDemoWatchersAsync(AppDbContext context)
        {
            if (await context.TaskWatchers.AnyAsync())
            {
                return;
            }

            var users = await context.Users.ToDictionaryAsync(u => u.Email!, u => u.Id);
            // Tiêu đề công việc không bắt buộc duy nhất nên lấy công việc tạo sớm nhất của mỗi tiêu đề
            var tasks = (await context.Tasks.OrderBy(t => t.Id).ToListAsync())
                .GroupBy(t => t.Title)
                .ToDictionary(g => g.Key, g => g.First());
            var now = DateTime.UtcNow;

            (string TaskTitle, string Email)[] watchers =
            [
                ("Xây dựng chức năng đăng nhập một lần", "hung.dang@mtms.local"),
                ("Xây dựng chức năng đăng nhập một lần", "ndtthu@gmail.com"),
                ("Thiết kế giao diện trang chủ cổng thông tin", "hung.dang@mtms.local"),
                ("Thiết kế giao diện trang chủ cổng thông tin", "bao.pham@mtms.local")
            ];

            foreach (var (taskTitle, email) in watchers)
            {
                // Máy đã đổi tên hoặc xóa công việc, tài khoản demo thì bỏ qua dòng đó
                if (!tasks.TryGetValue(taskTitle, out var task) || !users.TryGetValue(email, out var userId))
                {
                    continue;
                }

                context.TaskWatchers.Add(new TaskWatcher { TaskId = task.Id, UserId = userId, AddedAt = now });
            }
            await context.SaveChangesAsync();
        }

        // BR-SYS-02: bình luận demo (có nhắc tên) của vài công việc; chỉ tạo khi chưa có bình luận nào
        private static async Task SeedDemoCommentsAsync(AppDbContext context)
        {
            if (await context.TaskComments.AnyAsync())
            {
                return;
            }

            var users = await context.Users.ToDictionaryAsync(u => u.Email!, u => u.Id);
            // Tiêu đề công việc không bắt buộc duy nhất nên lấy công việc tạo sớm nhất của mỗi tiêu đề
            var tasks = (await context.Tasks.OrderBy(t => t.Id).ToListAsync())
                .GroupBy(t => t.Title)
                .ToDictionary(g => g.Key, g => g.First());
            var now = DateTime.UtcNow;

            (string TaskTitle, string AuthorEmail, TimeSpan Ago, string Content, string[] MentionEmails)[] comments =
            [
                ("Thiết kế giao diện trang chủ cổng thông tin", "khoa.tran@mtms.local", TimeSpan.FromDays(4) + TimeSpan.FromHours(3),
                    "Nhung ơi, trang chủ cần thêm khối thông báo nội bộ ở đầu trang, em xem giúp anh nhé.", ["nhung.le@mtms.local"]),
                ("Thiết kế giao diện trang chủ cổng thông tin", "nhung.le@mtms.local", TimeSpan.FromDays(3) + TimeSpan.FromHours(5),
                    "Em đã thêm khối thông báo và đang chỉnh bản điện thoại. Mai em gửi bản xem thử.", []),
                ("Thiết kế giao diện trang chủ cổng thông tin", "hung.dang@mtms.local", TimeSpan.FromDays(2) + TimeSpan.FromHours(1),
                    "Anh muốn logo công ty nằm bên trái, thanh menu giữ tối đa 6 mục.", []),
                ("Thiết kế giao diện trang chủ cổng thông tin", "khoa.tran@mtms.local", TimeSpan.FromDays(1) + TimeSpan.FromHours(6),
                    "Bảo gom giúp anh ý kiến của phòng Kinh doanh về trang chủ nhé.", ["bao.pham@mtms.local"]),
                ("Xây dựng chức năng đăng nhập một lần", "nhung.le@mtms.local", TimeSpan.FromDays(1) + TimeSpan.FromHours(2),
                    "Anh Khoa ơi, em đã nối xong với hệ thống tài khoản, anh duyệt giúp em nhé.", ["khoa.tran@mtms.local"]),
                ("Xây dựng chức năng đăng nhập một lần", "khoa.tran@mtms.local", TimeSpan.FromHours(20),
                    "Anh sẽ xem lại trong chiều nay.", []),
                ("Chuẩn bị dữ liệu nhập ban đầu", "khoa.tran@mtms.local", TimeSpan.FromDays(2),
                    "Bảo ơi, hạn nhập dữ liệu đã qua, em cập nhật tiến độ giúp anh.", ["bao.pham@mtms.local"]),
                ("Chuẩn bị dữ liệu nhập ban đầu", "bao.pham@mtms.local", TimeSpan.FromDays(1) + TimeSpan.FromHours(4),
                    "Em nhập được khoảng một nửa, còn thiếu danh sách nhân viên phòng Hành chính.", [])
            ];

            foreach (var (taskTitle, authorEmail, ago, content, mentionEmails) in comments)
            {
                // Máy đã đổi tên hoặc xóa công việc, tài khoản demo thì bỏ qua dòng đó
                if (!tasks.TryGetValue(taskTitle, out var task) || !users.TryGetValue(authorEmail, out var authorId))
                {
                    continue;
                }

                var comment = new TaskComment { TaskId = task.Id, UserId = authorId, Content = content, CreatedAt = now - ago };
                foreach (var email in mentionEmails.Where(users.ContainsKey))
                {
                    comment.Mentions.Add(new CommentMention { UserId = users[email] });
                }
                context.TaskComments.Add(comment);
            }
            await context.SaveChangesAsync();
        }

        internal static async Task SeedUserAsync(UserManager<AppUser> userManager, AppUser user, string password, Role role)
        {
            if (await userManager.FindByEmailAsync(user.Email!) != null)
            {
                return;
            }

            EnsureSucceeded(await userManager.CreateAsync(user, password));
            EnsureSucceeded(await userManager.AddToRoleAsync(user, role.ToString()));
        }

        private static void EnsureSucceeded(IdentityResult result)
        {
            if (!result.Succeeded)
            {
                var errors = string.Join("; ", result.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Khởi tạo dữ liệu thất bại: {errors}");
            }
        }
    }
}
