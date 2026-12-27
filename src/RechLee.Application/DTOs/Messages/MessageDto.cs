namespace RechLee.Application.DTOs.Messages;

/// <summary>
/// Doğrudan mesajlaşma (DM) tekil mesaj DTO'su.
/// </summary>
public sealed record MessageDto(
    Guid Id,
    Guid ConversationId,
    Guid SenderId,
    Guid RecipientId,
    string Content,
    bool IsRead,
    DateTimeOffset? ReadAt,
    DateTimeOffset CreatedAt);
