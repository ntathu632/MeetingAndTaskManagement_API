using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class MeetingMinutesConfiguration : IEntityTypeConfiguration<MeetingMinutes>
    {
        public void Configure(EntityTypeBuilder<MeetingMinutes> builder)
        {
            builder.ToTable("MeetingMinutes");
            builder.Property(m => m.Conclusion).HasMaxLength(4000);
            builder.Property(m => m.RowVersion).IsRowVersion();
            builder.HasIndex(m => m.MeetingId).IsUnique();

            builder.HasOne(m => m.Meeting)
                .WithOne()
                .HasForeignKey<MeetingMinutes>(m => m.MeetingId);
        }
    }
}
