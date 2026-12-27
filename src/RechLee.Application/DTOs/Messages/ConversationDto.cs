namespace RechLee.Application.DTOs.Messages;

/// <summary>
/// Kullanıcının sohbet kutusu listelemesi için sohbet özet DTO'su.
/// </summary>
public sealed record ConversationDto(
    Guid Id,
    MessageParticipantDto OtherUser,
    DateTimeOffset? LastMessageAt,
    string? LastMessagePreview,
    int UnreadCount,
    DateTimeOffset CreatedAt);
