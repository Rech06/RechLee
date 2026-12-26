namespace RechLee.Application.DTOs.Auth;

/// <summary>
/// Yeni kullanıcı kaydı için gerekli istek verileri.
/// </summary>
public sealed record RegisterRequest(
    string UserName,
    string Email,
    string DisplayName,
    string Password);
