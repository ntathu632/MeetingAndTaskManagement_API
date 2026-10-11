using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class ReminderLogConfiguration : IEntityTypeConfiguration<ReminderLog>
    {
        public void Configure(EntityTypeBuilder<ReminderLog> builder)
        {
            builder.Property(r => r.ReminderType).HasMaxLength(40).IsRequired();

            builder.HasIndex(r => new { r.UserId, r.ReminderType, r.EntityId, r.ScheduledFor }).IsUnique();

            builder.HasOne(r => r.User)
                .WithMany()
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
