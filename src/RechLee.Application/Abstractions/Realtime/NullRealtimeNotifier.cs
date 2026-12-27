using RechLee.Application.DTOs.Messages;

namespace RechLee.Application.Abstractions.Realtime;

/// <summary>
/// Gerçek zamanlı bildirim altyapısı kayıtlı olmadığında kullanılan güvenli varsayılan no-op implementasyon.
/// </summary>
internal sealed class NullRealtimeNotifier : IRealtimeNotifier
{
    public Task NotifyMessageReceivedAsync(
        MessageDto message,
        CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }

    public Task NotifyMessagesReadAsync(
        Guid conversationId,
        Guid readerUserId,
        Guid otherParticipantUserId,
        DateTimeOffset readAt,
        CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}
