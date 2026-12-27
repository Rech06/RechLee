using RechLee.Application.DTOs.Messages;
using RechLee.Application.DTOs.Posts;
using RechLee.Domain.Entities;

namespace RechLee.Application.Abstractions.Persistence;

/// <summary>
/// Doğrudan mesajlaşma (DM) sohbet ve mesaj sorguları ile okundu güncellemesi için veri erişim sözleşmesi.
/// </summary>
public interface IMessageReadRepository
{
    Task<CursorPagedResponse<ConversationDto>> GetConversationsAsync(
        Guid currentUserId,
        DateTimeOffset? cursorTimestamp,
        Guid? cursorId,
        int limit,
        CancellationToken cancellationToken = default);

    Task<Guid?> GetConversationIdByParticipantsAsync(
        Guid participantOneId,
        Guid participantTwoId,
        CancellationToken cancellationToken = default);

    Task<Conversation?> GetConversationByParticipantsForUpdateAsync(
        Guid participantOneId,
        Guid participantTwoId,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResponse<MessageDto>> GetConversationMessagesAsync(
        Guid conversationId,
        DateTimeOffset? cursorCreatedAt,
        Guid? cursorId,
        int limit,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Message>> GetUnreadMessagesForUpdateAsync(
        Guid conversationId,
        Guid recipientId,
        CancellationToken cancellationToken = default);

    Task<int> GetUnreadCountAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default);
}
