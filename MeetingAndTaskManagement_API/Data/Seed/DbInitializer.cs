using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Data.Seed
{
    // BR-SYS-02, FR-SYS-03: mỗi phần chỉ tạo khi chưa có nên chạy lại nhiều lần không bị trùng
    public static class DbInitializer
    {
        private const string AdminEmail = "admin@mtms.local";
        private const string AdminPassword = "Quantrihethong2026";
        private const string AdminFullName = "Quản trị viên";

        private const string TechnicalDepartmentCode = "KT";

        public static async Task InitializeAsync(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>();

            await context.Database.MigrateAsync();

            await SeedRolesAsync(roleManager);
            var admin = await SeedAdminAsync(userManager);
            await SeedDepartmentsAsync(context, admin.Id);
            await SeedEquipmentAsync(context, admin.Id);
            await SeedRoomsAsync(context, admin.Id);
            await SeedDemoUsersAsync(context, userManager, admin.Id);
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

        private static async Task<AppUser> SeedAdminAsync(UserManager<AppUser> userManager)
        {
            var admin = await userManager.FindByEmailAsync(AdminEmail);
            if (admin != null)
            {
                return admin;
            }

            admin = new AppUser
            {
                UserName = AdminEmail,
                Email = AdminEmail,
                FullName = AdminFullName,
                MustChangePassword = false
            };
            EnsureSucceeded(await userManager.CreateAsync(admin, AdminPassword));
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

        private static async Task SeedUserAsync(UserManager<AppUser> userManager, AppUser user, string password, Role role)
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
