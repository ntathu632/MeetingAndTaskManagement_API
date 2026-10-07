using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class EquipmentConfiguration : IEntityTypeConfiguration<Equipment>
    {
        public void Configure(EntityTypeBuilder<Equipment> builder)
        {
            builder.ToTable("Equipment");

            builder.Property(e => e.Name).HasMaxLength(100).IsRequired();
            builder.Property(e => e.IsActive).HasDefaultValue(true);

            builder.HasIndex(e => e.Name).IsUnique();
        }
    }
}
