namespace RechLee.Application.DTOs.Users;

/// <summary>
/// Kullanıcı profil detay bilgileri.
/// </summary>
public sealed record UserProfileDto(
    Guid Id,
    string UserName,
    string DisplayName,
    string? Bio,
    string? AvatarUrl,
    int FollowerCount,
    int FollowingCount,
    int PostCount,
    bool IsFollowingByMe,
    DateTimeOffset CreatedAt);
