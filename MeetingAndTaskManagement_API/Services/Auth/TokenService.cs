using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Options;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace MeetingAndTaskManagement_API.Services.Auth
{
    public class TokenService : ITokenService
    {
        // BR-AUTH-03
        private static readonly TimeSpan AccessTokenLifetime = TimeSpan.FromMinutes(60);
        private const int RefreshTokenBytes = 64;

        private readonly JwtOptions _jwtOptions;

        public TokenService(IOptions<JwtOptions> jwtOptions)
        {
            _jwtOptions = jwtOptions.Value;
        }

        public (string Token, DateTime ExpiresAt) CreateAccessToken(AppUser user, string role, Guid sessionId, DateTime now)
        {
            var expiresAt = now.Add(AccessTokenLifetime);
            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
                new Claim(JwtRegisteredClaimNames.Name, user.FullName),
                new Claim(AppClaimTypes.Role, role),
                new Claim(AppClaimTypes.SecurityStamp, user.SecurityStamp ?? string.Empty),
                new Claim(JwtRegisteredClaimNames.Sid, sessionId.ToString())
            };

            var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtOptions.Key));
            var token = new JwtSecurityToken(
                issuer: _jwtOptions.Issuer,
                audience: _jwtOptions.Audience,
                claims: claims,
                notBefore: now,
                expires: expiresAt,
                signingCredentials: new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256));

            return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
        }

        public string GenerateRefreshToken()
        {
            return Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(RefreshTokenBytes));
        }

        // BR-AUTH-03: chỉ lưu giá trị băm SHA-256 dạng hex
        public string HashRefreshToken(string refreshToken)
        {
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken))).ToLowerInvariant();
        }
    }
}
