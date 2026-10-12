using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class LabelConfiguration : IEntityTypeConfiguration<Label>
    {
        public void Configure(EntityTypeBuilder<Label> builder)
        {
            builder.Property(l => l.Name).HasMaxLength(100).IsRequired();
            builder.Property(l => l.Color).HasColumnType("char(7)").IsRequired();

            builder.HasIndex(l => l.Name).IsUnique().HasFilter("[IsDeleted] = 0");
        }
    }

    public class TaskLabelConfiguration : IEntityTypeConfiguration<TaskLabel>
    {
        public void Configure(EntityTypeBuilder<TaskLabel> builder)
        {
            builder.HasKey(l => new { l.TaskId, l.LabelId });

            builder.HasIndex(l => l.LabelId);

            builder.HasOne(l => l.Task)
                .WithMany(t => t.Labels)
                .HasForeignKey(l => l.TaskId);

            builder.HasOne(l => l.Label)
                .WithMany()
                .HasForeignKey(l => l.LabelId);
        }
    }
}
