using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class WorkTaskConfiguration : IEntityTypeConfiguration<WorkTask>
    {
        public void Configure(EntityTypeBuilder<WorkTask> builder)
        {
            builder.ToTable("Tasks");

            builder.Property(t => t.Title).HasMaxLength(200).IsRequired();
            builder.Property(t => t.Description).HasMaxLength(4000);
            builder.Property(t => t.StartDate).HasColumnType("date");
            builder.Property(t => t.DueDate).HasColumnType("date");
            // ValueGeneratedNever: luôn ghi giá trị của thực thể, nếu không thì Low (giá trị 0 của enum) bị coi là chưa gán và CSDL điền Medium
            builder.Property(t => t.Priority).HasDefaultValue(TaskPriority.Medium).ValueGeneratedNever();
            builder.Property(t => t.Status).HasDefaultValue(WorkTaskStatus.Todo);
            builder.Property(t => t.Progress).HasDefaultValue((byte)0);
            builder.Property(t => t.RequireApproval).HasDefaultValue(false);
            builder.Property(t => t.CancelReason).HasMaxLength(500);
            builder.Property(t => t.RowVersion).IsRowVersion();

            builder.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Tasks_Progress", "[Progress] BETWEEN 0 AND 100");
                t.HasCheckConstraint("CK_Tasks_DueAfterStart", "[StartDate] IS NULL OR [DueDate] IS NULL OR [DueDate] >= [StartDate]");
            });

            builder.HasIndex(t => new { t.AssigneeId, t.Status, t.DueDate });
            builder.HasIndex(t => new { t.ProjectId, t.Status });
            builder.HasIndex(t => t.MeetingId);
            builder.HasIndex(t => t.AssignerId);

            builder.HasOne(t => t.Project)
                .WithMany()
                .HasForeignKey(t => t.ProjectId);

            builder.HasOne(t => t.Meeting)
                .WithMany()
                .HasForeignKey(t => t.MeetingId);

            builder.HasOne(t => t.Assignee)
                .WithMany()
                .HasForeignKey(t => t.AssigneeId);

            builder.HasOne(t => t.Assigner)
                .WithMany()
                .HasForeignKey(t => t.AssignerId);
        }
    }
}
