namespace RechLee.Application.DTOs.Likes;

/// <summary>
/// Gönderi beğenme veya beğeniyi geri alma sonrası güncel durum.
/// </summary>
public sealed record LikeStatusDto(
    Guid PostId,
    bool IsLiked,
    int LikeCount);
