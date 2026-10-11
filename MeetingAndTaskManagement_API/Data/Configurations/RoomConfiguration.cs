using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class RoomConfiguration : IEntityTypeConfiguration<Room>
    {
        public void Configure(EntityTypeBuilder<Room> builder)
        {
            builder.Property(r => r.Name).HasMaxLength(100).IsRequired();
            builder.Property(r => r.Location).HasMaxLength(200);
            builder.Property(r => r.ImageFile).HasMaxLength(200);
            builder.Property(r => r.IsActive).HasDefaultValue(true);

            builder.HasIndex(r => r.Name).IsUnique().HasFilter("[IsDeleted] = 0");

            builder.ToTable(t => t.HasCheckConstraint("CK_Rooms_Capacity", "[Capacity] BETWEEN 1 AND 500"));
        }
    }
}
