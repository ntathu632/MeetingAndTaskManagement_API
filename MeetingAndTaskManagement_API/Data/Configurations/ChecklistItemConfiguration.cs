using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class ChecklistItemConfiguration : IEntityTypeConfiguration<ChecklistItem>
    {
        public void Configure(EntityTypeBuilder<ChecklistItem> builder)
        {
            builder.Property(c => c.Content).HasMaxLength(200).IsRequired();
            builder.Property(c => c.IsDone).HasDefaultValue(false);

            builder.HasIndex(c => new { c.TaskId, c.SortOrder });

            builder.HasOne(c => c.Task)
                .WithMany(t => t.ChecklistItems)
                .HasForeignKey(c => c.TaskId);
        }
    }
}
