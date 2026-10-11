using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class TaskHistoryConfiguration : IEntityTypeConfiguration<TaskHistory>
    {
        public void Configure(EntityTypeBuilder<TaskHistory> builder)
        {
            builder.Property(h => h.Field).HasMaxLength(30);
            builder.Property(h => h.Note).HasMaxLength(500);

            builder.HasIndex(h => new { h.TaskId, h.ChangedAt });

            builder.HasOne(h => h.Task)
                .WithMany(t => t.Histories)
                .HasForeignKey(h => h.TaskId);

            builder.HasOne(h => h.User)
                .WithMany()
                .HasForeignKey(h => h.UserId);
        }
    }
}
