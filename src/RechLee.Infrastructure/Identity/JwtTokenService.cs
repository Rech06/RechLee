using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using RechLee.Application.Abstractions.Identity;
using RechLee.Infrastructure.Options;

namespace RechLee.Infrastructure.Identity;

/// <summary>
/// Kısa ömürlü JWT Access Token üretimi ile SHA-256 özetli Refresh Token işlemlerini yürütür.
/// </summary>
public sealed class JwtTokenService : ITokenService
{
    private const int MinimumKeyByteLength = 32;
    private const int RefreshTokenByteLength = 64;

    private readonly JwtOptions _options;

    public JwtTokenService(IOptions<JwtOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
    }

    public AccessTokenResult GenerateAccessToken(
        Guid userId,
        string userName,
        string email,
        IReadOnlyList<string> roles)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("Kullanıcı kimliği boş olamaz.", nameof(userId));
        }

        if (string.IsNullOrWhiteSpace(_options.Key) ||
            Encoding.UTF8.GetByteCount(_options.Key) < MinimumKeyByteLength)
        {
            throw new InvalidOperationException(
                $"JWT imzalama anahtarı (Jwt:Key) en az {MinimumKeyByteLength} byte uzunluğunda yapılandırılmalıdır.");
        }

        var utcNow = DateTimeOffset.UtcNow;
        var expirationMinutes = _options.AccessTokenExpirationMinutes > 0
            ? Math.Min(_options.AccessTokenExpirationMinutes, 15)
            : 15;
        var expiresAt = utcNow.AddMinutes(expirationMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(JwtRegisteredClaimNames.UniqueName, userName),
            new(JwtRegisteredClaimNames.Email, email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        foreach (var role in roles)
        {
            if (!string.IsNullOrWhiteSpace(role))
            {
                claims.Add(new Claim(ClaimTypes.Role, role));
            }
        }

        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Key));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var tokenDescriptor = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: utcNow.UtcDateTime,
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials);

        var token = new JwtSecurityTokenHandler().WriteToken(tokenDescriptor);
        return new AccessTokenResult(token, expiresAt);
    }

    public string GenerateRefreshToken()
    {
        var randomBytes = RandomNumberGenerator.GetBytes(RefreshTokenByteLength);
        return Convert.ToBase64String(randomBytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public string HashToken(string rawToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            throw new ArgumentException("Özetlenecek token boş olamaz.", nameof(rawToken));
        }

        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken.Trim()));
        return Convert.ToHexString(hashBytes);
    }

    public DateTimeOffset GetRefreshTokenExpiration(DateTimeOffset utcNow)
    {
        var days = _options.RefreshTokenExpirationDays > 0
            ? _options.RefreshTokenExpirationDays
            : 7;

        return utcNow.ToUniversalTime().AddDays(days);
    }
}
