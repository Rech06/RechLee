namespace RechLee.API.Services;

/// <summary>
/// Bağlantı kopması nedeniyle sonlandırılan arama bilgisini temsil eder.
/// </summary>
public sealed record EndedCallInfo(string CallId, Guid OtherParticipantId);

/// <summary>
/// Çevrimiçi SignalR bağlantılarını ve aktif sesli/görüntülü arama oturumlarını atomik olarak yönetir.
/// </summary>
public interface ICallSessionManager
{
    void OnUserConnected(Guid userId, string connectionId);

    EndedCallInfo? OnUserDisconnected(Guid userId, string connectionId);

    bool TryCreateCall(
        Guid callerId,
        string callerConnectionId,
        Guid recipientId,
        string callType,
        out string callId,
        out string errorMessage);

    bool TryAcceptCall(
        string callId,
        Guid calleeId,
        string calleeConnectionId,
        out Guid callerId,
        out string errorMessage);

    bool TryRejectCall(
        string callId,
        Guid calleeId,
        out Guid callerId,
        out string errorMessage);

    bool TryEndCall(
        string callId,
        Guid userId,
        out Guid otherParticipantId,
        out string errorMessage);

    bool TryGetOtherParticipant(
        string callId,
        Guid userId,
        out Guid otherParticipantId);

    void RemoveCallIfRinging(string callId);
}
