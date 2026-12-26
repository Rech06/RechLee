namespace RechLee.Application.Abstractions.Identity;

/// <summary>
/// Oluşturulan kısa ömürlü JWT Access Token bilgisini taşır.
/// </summary>
public sealed record AccessTokenResult(
    string Token,
    DateTimeOffset ExpiresAt);

/// <summary>
/// JWT Access Token üretimi ile kriptografik Refresh Token üretimi ve SHA-256 özetleme sözleşmesi.
/// </summary>
public interface ITokenService
{
    AccessTokenResult GenerateAccessToken(
        Guid userId,
        string userName,
        string email,
        IReadOnlyList<string> roles);

    string GenerateRefreshToken();

    string HashToken(string rawToken);

    DateTimeOffset GetRefreshTokenExpiration(DateTimeOffset utcNow);
}
