namespace RechLee.Application.DTOs.Auth;

/// <summary>
/// Aktif oturumu sonlandırmak ve Refresh Token'ı iptal etmek için kullanılan istek.
/// </summary>
public sealed record LogoutRequest(string RefreshToken);
