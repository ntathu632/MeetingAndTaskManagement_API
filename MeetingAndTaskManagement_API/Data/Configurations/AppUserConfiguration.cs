using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
    {
        public void Configure(EntityTypeBuilder<AppUser> builder)
        {
            builder.Property(u => u.FullName).HasMaxLength(100).IsRequired();
            builder.Property(u => u.Position).HasMaxLength(100);
            builder.Property(u => u.AvatarPath).HasMaxLength(300);

            // Giá trị mặc định đã gán ở entity nên EF luôn gửi giá trị lên, DEFAULT chỉ dùng khi chèn bằng SQL
            builder.Property(u => u.IsActive).HasDefaultValue(true).ValueGeneratedNever();
            builder.Property(u => u.MustChangePassword).HasDefaultValue(true).ValueGeneratedNever();
            builder.Property(u => u.MeetingReminderMinutes)
                .HasDefaultValue(AppUser.DefaultMeetingReminderMinutes)
                .ValueGeneratedNever();
            builder.Property(u => u.IsAnonymized).HasDefaultValue(false);

            // SRS 7.1: email duy nhất
            builder.HasIndex(u => u.NormalizedEmail).IsUnique();
        }
    }
}
