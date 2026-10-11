using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class EmailOutboxConfiguration : IEntityTypeConfiguration<EmailOutbox>
    {
        public void Configure(EntityTypeBuilder<EmailOutbox> builder)
        {
            builder.ToTable("EmailOutbox");
            builder.Property(e => e.ToEmail).HasMaxLength(256).IsRequired();
            builder.Property(e => e.Subject).HasMaxLength(200).IsRequired();
            builder.Property(e => e.HtmlBody).IsRequired();
            builder.Property(e => e.LastError).HasMaxLength(1000);
            builder.Property(e => e.Attempts).HasDefaultValue(0);

            builder.HasIndex(e => new { e.Status, e.NextAttemptAt });
        }
    }
}
