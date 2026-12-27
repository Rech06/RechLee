using Microsoft.AspNetCore.SignalR;
using RechLee.API.Hubs;
using RechLee.Application.Abstractions.Realtime;
using RechLee.Application.DTOs.Messages;
using RechLee.Application.DTOs.Realtime;

namespace RechLee.API.Services;

/// <summary>
/// Doğrudan mesajlaşma (DM) olaylarını SignalR üzerinden ilgili kullanıcı bağlantılarına iletir.
/// </summary>
public sealed class SignalRRealtimeNotifier : IRealtimeNotifier
{
    private readonly IHubContext<ChatHub> _hubContext;
    private readonly ILogger<SignalRRealtimeNotifier> _logger;

    public SignalRRealtimeNotifier(
        IHubContext<ChatHub> hubContext,
        ILogger<SignalRRealtimeNotifier> logger)
    {
        ArgumentNullException.ThrowIfNull(hubContext);
        ArgumentNullException.ThrowIfNull(logger);

        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task NotifyMessageReceivedAsync(
        MessageDto message,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        await SendToUserSafeAsync(
            message.RecipientId,
            "ReceiveMessage",
            message,
            message.ConversationId,
            message.Id,
            cancellationToken);

        await SendToUserSafeAsync(
            message.SenderId,
            "ReceiveMessage",
            message,
            message.ConversationId,
            message.Id,
            cancellationToken);
    }

    public async Task NotifyMessagesReadAsync(
        Guid conversationId,
        Guid readerUserId,
        Guid otherParticipantUserId,
        DateTimeOffset readAt,
        CancellationToken cancellationToken = default)
    {
        var payload = new MessagesReadNotificationDto(conversationId, readerUserId, readAt);

        await SendToUserSafeAsync(
            otherParticipantUserId,
            "MessagesRead",
            payload,
            conversationId,
            entityId: null,
            cancellationToken);
    }

    private async Task SendToUserSafeAsync<TPayload>(
        Guid targetUserId,
        string methodName,
        TPayload payload,
        Guid conversationId,
        Guid? entityId,
        CancellationToken cancellationToken)
    {
        try
        {
            await _hubContext.Clients
                .User(targetUserId.ToString())
                .SendAsync(methodName, payload, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "SignalR '{MethodName}' bildirimi iletilemedi. TargetUserId: {TargetUserId}, ConversationId: {ConversationId}, EntityId: {EntityId}",
                methodName,
                targetUserId,
                conversationId,
                entityId);
        }
    }
}
