using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class MeetingTaskConfiguration : IEntityTypeConfiguration<MeetingTask>
    {
        public void Configure(EntityTypeBuilder<MeetingTask> builder)
        {
            builder.HasKey(m => new { m.MeetingId, m.TaskId });
            builder.HasIndex(m => m.TaskId);

            builder.HasOne(m => m.Meeting)
                .WithMany()
                .HasForeignKey(m => m.MeetingId);
            builder.HasOne(m => m.Task)
                .WithMany()
                .HasForeignKey(m => m.TaskId);
            builder.HasOne(m => m.Linker)
                .WithMany()
                .HasForeignKey(m => m.LinkedBy);
        }
    }
}
