using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class DepartmentConfiguration : IEntityTypeConfiguration<Department>
    {
        public void Configure(EntityTypeBuilder<Department> builder)
        {
            builder.Property(d => d.Code).HasMaxLength(20).IsRequired();
            builder.Property(d => d.Name).HasMaxLength(100).IsRequired();
            builder.Property(d => d.Description).HasMaxLength(500);

            builder.HasIndex(d => d.Code).IsUnique().HasFilter("[IsDeleted] = 0");

            builder.HasOne(d => d.Parent)
                .WithMany(d => d.Children)
                .HasForeignKey(d => d.ParentId);

            builder.HasOne(d => d.Manager)
                .WithMany()
                .HasForeignKey(d => d.ManagerId);

            builder.HasMany(d => d.Members)
                .WithOne(u => u.Department)
                .HasForeignKey(u => u.DepartmentId);
        }
    }
}
