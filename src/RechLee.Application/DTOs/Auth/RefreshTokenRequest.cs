namespace RechLee.Application.DTOs.Auth;

/// <summary>
/// Access ve Refresh Token rotasyonu için yenileme anahtarı isteği.
/// </summary>
public sealed record RefreshTokenRequest(string RefreshToken);
