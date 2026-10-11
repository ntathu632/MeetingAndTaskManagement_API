using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class TaskWatcherConfiguration : IEntityTypeConfiguration<TaskWatcher>
    {
        public void Configure(EntityTypeBuilder<TaskWatcher> builder)
        {
            builder.HasKey(w => new { w.TaskId, w.UserId });

            // Danh sách công việc một người đang theo dõi
            builder.HasIndex(w => w.UserId);

            builder.HasOne(w => w.Task)
                .WithMany(t => t.Watchers)
                .HasForeignKey(w => w.TaskId);

            builder.HasOne(w => w.User)
                .WithMany()
                .HasForeignKey(w => w.UserId);
        }
    }
}
