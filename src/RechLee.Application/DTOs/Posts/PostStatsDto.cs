namespace RechLee.Application.DTOs.Posts;

/// <summary>
/// Gönderi beğeni ve yorum istatistikleri.
/// </summary>
public sealed record PostStatsDto(
    int LikeCount,
    int CommentCount,
    bool IsLikedByMe);
