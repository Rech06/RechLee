namespace RechLee.Application.DTOs.Comments;

/// <summary>
/// Gönderi kök yorumu ve varsa 1. seviye yanıtlarını içeren DTO.
/// </summary>
public sealed record CommentDto(
    Guid Id,
    Guid PostId,
    string Content,
    DateTimeOffset CreatedAt,
    CommentAuthorDto Author,
    IReadOnlyList<CommentReplyDto> Replies);
