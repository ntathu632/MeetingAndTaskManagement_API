using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class MeetingConfiguration : IEntityTypeConfiguration<Meeting>
    {
        public void Configure(EntityTypeBuilder<Meeting> builder)
        {
            builder.Property(m => m.Title).HasMaxLength(200).IsRequired();
            builder.Property(m => m.Description).HasMaxLength(4000);
            builder.Property(m => m.OnlineLink).HasMaxLength(500);
            builder.Property(m => m.CancelReason).HasMaxLength(500);
            builder.Property(m => m.IsRoomBooking).HasDefaultValue(false);
            builder.Property(m => m.IsPrivate).HasDefaultValue(false);
            builder.Property(m => m.GuestsCanInviteOthers).HasDefaultValue(true);
            builder.Property(m => m.RowVersion).IsRowVersion();

            builder.ToTable(t => t.HasCheckConstraint("CK_Meetings_EndAfterStart", "[EndTime] > [StartTime]"));

            // Kiểm tra trùng phòng (BR-MTG-02), lịch theo ngày, chuỗi lặp
            builder.HasIndex(m => new { m.RoomId, m.StartTime, m.EndTime }).IncludeProperties(m => m.Status);
            builder.HasIndex(m => m.StartTime);
            builder.HasIndex(m => m.SeriesId);
            builder.HasIndex(m => m.ProjectId);

            builder.HasOne(m => m.Room)
                .WithMany()
                .HasForeignKey(m => m.RoomId);

            builder.HasOne(m => m.Organizer)
                .WithMany()
                .HasForeignKey(m => m.OrganizerId);

            builder.HasOne(m => m.Chair)
                .WithMany()
                .HasForeignKey(m => m.ChairId);

            builder.HasOne(m => m.Secretary)
                .WithMany()
                .HasForeignKey(m => m.SecretaryId);

            builder.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(m => m.CancelledBy);

            builder.HasOne(m => m.Project)
                .WithMany()
                .HasForeignKey(m => m.ProjectId);
            builder.HasOne(m => m.Series)
                .WithMany(s => s.Meetings)
                .HasForeignKey(m => m.SeriesId);
        }
    }
}
