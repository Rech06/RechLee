using RechLee.Application.DTOs.Messages;

namespace RechLee.Application.Abstractions.Realtime;

/// <summary>
/// Doğrudan mesajlaşma olaylarını bağlı istemcilere gerçek zamanlı iletmek için Application port arayüzü.
/// </summary>
public interface IRealtimeNotifier
{
    /// <summary>
    /// Yeni oluşturulan mesajı alıcıya ve gönderenin aktif oturumlarına iletir.
    /// </summary>
    Task NotifyMessageReceivedAsync(MessageDto message, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sohbetteki mesajların okunduğu bilgisini karşı katılımcıya iletir.
    /// </summary>
    Task NotifyMessagesReadAsync(
        Guid conversationId,
        Guid readerUserId,
        Guid otherParticipantUserId,
        DateTimeOffset readAt,
        CancellationToken cancellationToken = default);
}
