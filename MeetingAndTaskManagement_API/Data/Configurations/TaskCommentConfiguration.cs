using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class TaskCommentConfiguration : IEntityTypeConfiguration<TaskComment>
    {
        public void Configure(EntityTypeBuilder<TaskComment> builder)
        {
            builder.Property(c => c.Content).HasColumnType("nvarchar(max)").IsRequired();

            // BR-TSK-10: 1–5.000 ký tự
            builder.ToTable(t => t.HasCheckConstraint("CK_TaskComments_Content", "LEN([Content]) BETWEEN 1 AND 5000"));

            builder.HasIndex(c => new { c.TaskId, c.CreatedAt });

            builder.HasOne(c => c.Task)
                .WithMany(t => t.Comments)
                .HasForeignKey(c => c.TaskId);

            builder.HasOne(c => c.User)
                .WithMany()
                .HasForeignKey(c => c.UserId);
        }
    }

    public class CommentMentionConfiguration : IEntityTypeConfiguration<CommentMention>
    {
        public void Configure(EntityTypeBuilder<CommentMention> builder)
        {
            builder.HasKey(m => new { m.CommentId, m.UserId });

            builder.HasIndex(m => m.UserId);

            builder.HasOne(m => m.Comment)
                .WithMany(c => c.Mentions)
                .HasForeignKey(m => m.CommentId);

            builder.HasOne(m => m.User)
                .WithMany()
                .HasForeignKey(m => m.UserId);
        }
    }
}
