using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSetting>
    {
        public void Configure(EntityTypeBuilder<SystemSetting> builder)
        {
            builder.HasKey(s => s.Key);
            builder.Property(s => s.Key).HasMaxLength(50);
            builder.Property(s => s.Value).HasMaxLength(200).IsRequired();

            builder.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(s => s.UpdatedBy)
                .OnDelete(DeleteBehavior.NoAction);
        }
    }
}
