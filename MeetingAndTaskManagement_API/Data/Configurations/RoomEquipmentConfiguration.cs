using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class RoomEquipmentConfiguration : IEntityTypeConfiguration<RoomEquipment>
    {
        public void Configure(EntityTypeBuilder<RoomEquipment> builder)
        {
            builder.ToTable("RoomEquipment");
            builder.HasKey(re => new { re.RoomId, re.EquipmentId });

            // khớp bộ lọc xóa mềm của Room (tránh cảnh báo EF 10622)
            builder.HasQueryFilter(re => !re.Room.IsDeleted);

            builder.HasOne(re => re.Room)
                .WithMany(r => r.RoomEquipments)
                .HasForeignKey(re => re.RoomId);

            builder.HasOne(re => re.Equipment)
                .WithMany(e => e.RoomEquipments)
                .HasForeignKey(re => re.EquipmentId);
        }
    }
}
