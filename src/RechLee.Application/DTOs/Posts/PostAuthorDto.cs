namespace RechLee.Application.DTOs.Posts;

/// <summary>
/// Gönderi sahibinin özet bilgisi.
/// </summary>
public sealed record PostAuthorDto(
    Guid Id,
    string UserName,
    string DisplayName,
    string? AvatarUrl,
    bool IsFollowingByMe);
