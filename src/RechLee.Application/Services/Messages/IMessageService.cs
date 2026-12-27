using RechLee.Application.DTOs.Messages;
using RechLee.Application.DTOs.Posts;

namespace RechLee.Application.Services.Messages;

/// <summary>
/// Kullanıcılar arası doğrudan mesajlaşma (DM) sohbet ve mesaj kullanım senaryoları.
/// </summary>
public interface IMessageService
{
    Task<CursorPagedResponse<ConversationDto>> GetConversationsAsync(
        string? cursor = null,
        int limit = 20,
        CancellationToken cancellationToken = default);

    Task<UnreadMessagesCountDto> GetUnreadCountAsync(
        CancellationToken cancellationToken = default);

    Task<CursorPagedResponse<MessageDto>> GetMessagesWithUserAsync(
        Guid otherUserId,
        string? cursor = null,
        int limit = 30,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResponse<MessageDto>> GetConversationMessagesAsync(
        Guid conversationId,
        string? cursor = null,
        int limit = 30,
        CancellationToken cancellationToken = default);

    Task<MessageDto> SendMessageAsync(
        SendMessageRequest request,
        CancellationToken cancellationToken = default);

    Task<MarkConversationReadResponseDto> MarkConversationAsReadAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default);
}
