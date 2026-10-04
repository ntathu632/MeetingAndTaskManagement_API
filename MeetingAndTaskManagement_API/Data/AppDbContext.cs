using System.Linq.Expressions;
using System.Security.Claims;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Models.Domain.Interfaces;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Data
{
    public class AppDbContext : IdentityDbContext<AppUser, AppRole, int>
    {
        private const string CreatedByColumn = "CreatedBy";

        private readonly IHttpContextAccessor _httpContextAccessor;

        public AppDbContext(DbContextOptions<AppDbContext> options, IHttpContextAccessor httpContextAccessor)
            : base(options)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public DbSet<Department> Departments { get; set; }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            // SRS 7.1: thời gian lưu UTC, kiểu datetime2(0)
            configurationBuilder.Properties<DateTime>().HaveColumnType("datetime2(0)");
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                var clrType = entityType.ClrType;

                if (typeof(IAuditableEntity).IsAssignableFrom(clrType))
                {
                    modelBuilder.Entity(clrType).HasOne(typeof(AppUser)).WithMany().HasForeignKey(CreatedByColumn);
                    modelBuilder.Entity(clrType).HasOne(typeof(AppUser)).WithMany().HasForeignKey(nameof(IAuditableEntity.UpdatedBy));
                }

                if (typeof(ISoftDeletable).IsAssignableFrom(clrType))
                {
                    modelBuilder.Entity(clrType).Property(nameof(ISoftDeletable.IsDeleted)).HasDefaultValue(false);
                    modelBuilder.Entity(clrType).HasQueryFilter(BuildNotDeletedFilter(clrType));
                }
            }

            // SRS 7.1, BR-GEN-02: không xóa dây chuyền
            foreach (var foreignKey in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
            {
                foreignKey.DeleteBehavior = DeleteBehavior.NoAction;
            }
        }

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            ApplyAuditValues();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        private void ApplyAuditValues()
        {
            var now = DateTime.UtcNow;
            var currentUserId = GetCurrentUserId();

            foreach (var entry in ChangeTracker.Entries<IAuditableEntity>())
            {
                if (entry.State == EntityState.Added)
                {
                    entry.Entity.CreatedAt = now;
                    // Không có người dùng đăng nhập (seed, tác vụ nền) thì giữ CreatedBy do nơi gọi gán sẵn
                    if (currentUserId.HasValue)
                    {
                        entry.Property(CreatedByColumn).CurrentValue = currentUserId.Value;
                    }
                }
                else if (entry.State == EntityState.Modified)
                {
                    entry.Entity.UpdatedAt = now;
                    entry.Entity.UpdatedBy = currentUserId ?? entry.Entity.UpdatedBy;
                }
            }
        }

        private int? GetCurrentUserId()
        {
            var value = _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(value, out var userId) ? userId : null;
        }

        private static LambdaExpression BuildNotDeletedFilter(Type clrType)
        {
            var parameter = Expression.Parameter(clrType, "e");
            var isDeleted = Expression.Property(parameter, nameof(ISoftDeletable.IsDeleted));
            return Expression.Lambda(Expression.Not(isDeleted), parameter);
        }
    }
}
