using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class MeetingParticipantConfiguration : IEntityTypeConfiguration<MeetingParticipant>
    {
        public void Configure(EntityTypeBuilder<MeetingParticipant> builder)
        {
            builder.HasKey(p => new { p.MeetingId, p.UserId });

            builder.Property(p => p.ResponseComment).HasMaxLength(500);
            builder.Property(p => p.Response).HasDefaultValue(ParticipantResponse.Pending);
            builder.Property(p => p.Attendance).HasDefaultValue(Attendance.Unknown);

            // Lịch cá nhân, rảnh/bận
            builder.HasIndex(p => new { p.UserId, p.MeetingId });

            builder.HasOne(p => p.Meeting)
                .WithMany(m => m.Participants)
                .HasForeignKey(p => p.MeetingId);

            builder.HasOne(p => p.User)
                .WithMany()
                .HasForeignKey(p => p.UserId);

            builder.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(p => p.InvitedBy);
        }
    }
}
