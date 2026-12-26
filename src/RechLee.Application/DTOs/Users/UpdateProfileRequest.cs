namespace RechLee.Application.DTOs.Users;

/// <summary>
/// Kullanıcı profil güncelleme isteği.
/// </summary>
public sealed record UpdateProfileRequest(
    string UserName,
    string DisplayName,
    string? Bio);
