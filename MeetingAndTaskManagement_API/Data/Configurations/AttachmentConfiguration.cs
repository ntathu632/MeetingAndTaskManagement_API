using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class AttachmentConfiguration : IEntityTypeConfiguration<Attachment>
    {
        public void Configure(EntityTypeBuilder<Attachment> builder)
        {
            builder.Property(a => a.FileName).HasMaxLength(255).IsRequired();
            builder.Property(a => a.StoredPath).HasMaxLength(300).IsRequired();
            builder.Property(a => a.ContentType).HasMaxLength(100).IsRequired();

            builder.HasIndex(a => new { a.EntityType, a.EntityId });

            builder.HasOne(a => a.Uploader)
                .WithMany()
                .HasForeignKey(a => a.UploadedBy);
        }
    }
}
