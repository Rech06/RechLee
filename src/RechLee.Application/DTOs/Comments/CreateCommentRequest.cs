namespace RechLee.Application.DTOs.Comments;

/// <summary>
/// Yeni yorum veya 1. seviye yanıt oluşturma isteği.
/// </summary>
public sealed record CreateCommentRequest(
    string Content,
    Guid? ParentCommentId = null);
