using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class MeetingAgendaItemConfiguration : IEntityTypeConfiguration<MeetingAgendaItem>
    {
        public void Configure(EntityTypeBuilder<MeetingAgendaItem> builder)
        {
            builder.Property(a => a.Title).HasMaxLength(200).IsRequired();
            builder.Property(a => a.IsDiscussed).HasDefaultValue(false);

            builder.HasIndex(a => new { a.MeetingId, a.SortOrder });

            builder.HasOne(a => a.Meeting)
                .WithMany(m => m.AgendaItems)
                .HasForeignKey(a => a.MeetingId);

            builder.HasOne(a => a.Presenter)
                .WithMany()
                .HasForeignKey(a => a.PresenterId);
        }
    }
}
