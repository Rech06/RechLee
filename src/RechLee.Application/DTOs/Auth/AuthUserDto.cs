namespace RechLee.Application.DTOs.Auth;

/// <summary>
/// Oturum açmış kullanıcı özeti.
/// </summary>
public sealed record AuthUserDto(
    Guid Id,
    string UserName,
    string Email,
    string DisplayName,
    string? AvatarUrl,
    IReadOnlyList<string> Roles);
