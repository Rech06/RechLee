namespace RechLee.Application.DTOs.Auth;

/// <summary>
/// Kimlik doğrulama veya token yenileme sonrası dönen token ve kullanıcı yanıtı.
/// </summary>
public sealed record AuthResponse(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset ExpiresAt,
    AuthUserDto User);
