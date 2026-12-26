namespace RechLee.Application.DTOs.Comments;

/// <summary>
/// Yorum veya yanıt yazarının özet bilgisi.
/// </summary>
public sealed record CommentAuthorDto(
    Guid Id,
    string UserName,
    string DisplayName,
    string? AvatarUrl);
