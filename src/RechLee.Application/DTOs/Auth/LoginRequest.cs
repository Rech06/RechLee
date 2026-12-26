namespace RechLee.Application.DTOs.Auth;

/// <summary>
/// Kullanıcı girişi için gerekli kimlik bilgileri.
/// </summary>
public sealed record LoginRequest(
    string EmailOrUserName,
    string Password);
