namespace RechLee.Application.DTOs.Messages;

/// <summary>
/// Bir sohbetteki okunmamış mesajları okundu işaretleme sonucu.
/// </summary>
public sealed record MarkConversationReadResponseDto(
    Guid ConversationId,
    int MarkedCount,
    DateTimeOffset ReadAt);
