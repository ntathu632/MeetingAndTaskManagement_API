using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MeetingAndTaskManagement_API.Data.Configurations
{
    public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
    {
        // SHA-256 dạng hex (BR-AUTH-03)
        private const int TokenHashLength = 64;
        // Độ dài tối đa của địa chỉ IPv6 dạng chuỗi
        private const int IpAddressMaxLength = 45;

        public void Configure(EntityTypeBuilder<RefreshToken> builder)
        {
            builder.Property(t => t.TokenHash).HasMaxLength(TokenHashLength).IsFixedLength().IsUnicode(false).IsRequired();
            builder.Property(t => t.ReplacedByTokenHash).HasMaxLength(TokenHashLength).IsFixedLength().IsUnicode(false);
            builder.Property(t => t.CreatedByIp).HasMaxLength(IpAddressMaxLength);

            builder.HasIndex(t => t.TokenHash).IsUnique();
            builder.HasIndex(t => t.UserId);
            builder.HasIndex(t => t.SessionId);

            builder.HasOne(t => t.User)
                .WithMany()
                .HasForeignKey(t => t.UserId);
        }
    }
}
