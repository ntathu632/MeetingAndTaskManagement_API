using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class ActivityLogConfiguration : IEntityTypeConfiguration<ActivityLog>
    {
        public void Configure(EntityTypeBuilder<ActivityLog> builder)
        {
            builder.Property(l => l.Action).HasMaxLength(40).IsRequired();
            builder.Property(l => l.EntityType).HasMaxLength(20);
            builder.Property(l => l.Detail).HasMaxLength(1000);
            builder.Property(l => l.IpAddress).HasMaxLength(45);
            builder.Property(l => l.IsAdminOverride).HasDefaultValue(false);

            builder.HasIndex(l => l.CreatedAt).IsDescending();
            builder.HasIndex(l => new { l.UserId, l.CreatedAt }).IsDescending(false, true);

            builder.HasOne(l => l.User)
                .WithMany()
                .HasForeignKey(l => l.UserId);
        }
    }
}
