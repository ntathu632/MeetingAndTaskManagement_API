using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class MeetingSeriesConfiguration : IEntityTypeConfiguration<MeetingSeries>
    {
        public void Configure(EntityTypeBuilder<MeetingSeries> builder)
        {
            builder.ToTable("MeetingSeries");

            builder.Property(s => s.RecurrenceRule).HasMaxLength(500).IsRequired();

            builder.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(s => s.CreatedBy);
        }
    }
}
