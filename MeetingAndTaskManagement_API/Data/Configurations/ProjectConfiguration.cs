using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class ProjectConfiguration : IEntityTypeConfiguration<Project>
    {
        public void Configure(EntityTypeBuilder<Project> builder)
        {
            builder.Property(p => p.Name).HasMaxLength(200).IsRequired();
            builder.Property(p => p.Description).HasMaxLength(4000);
            builder.Property(p => p.StartDate).HasColumnType("date");
            builder.Property(p => p.EndDate).HasColumnType("date");
            builder.Property(p => p.Status).HasDefaultValue(ProjectStatus.Planning);
            builder.Property(p => p.IsArchived).HasDefaultValue(false);
            builder.Property(p => p.RowVersion).IsRowVersion();

            builder.ToTable(t => t.HasCheckConstraint(
                "CK_Projects_EndAfterStart",
                "[StartDate] IS NULL OR [EndDate] IS NULL OR [EndDate] >= [StartDate]"));

            builder.HasIndex(p => new { p.IsArchived, p.Status });

            builder.HasOne(p => p.Owner)
                .WithMany()
                .HasForeignKey(p => p.OwnerId);
        }
    }
}
