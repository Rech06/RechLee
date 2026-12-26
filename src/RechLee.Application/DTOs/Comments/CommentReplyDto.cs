namespace RechLee.Application.DTOs.Comments;

/// <summary>
/// Kök yoruma eklenmiş 1. seviye yanıt DTO'su.
/// </summary>
public sealed record CommentReplyDto(
    Guid Id,
    Guid PostId,
    Guid ParentCommentId,
    string Content,
    DateTimeOffset CreatedAt,
    CommentAuthorDto Author);
