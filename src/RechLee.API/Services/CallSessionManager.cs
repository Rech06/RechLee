namespace RechLee.API.Services;

/// <summary>
/// Thread-safe bellek içi SignalR bağlantı takipçisi ve WebRTC arama oturum yöneticisi.
/// </summary>
public sealed class CallSessionManager : ICallSessionManager
{
    public const string AudioCallType = "audio";
    public const string VideoCallType = "video";

    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, HashSet<string>> _userConnections = [];
    private readonly Dictionary<string, CallSession> _callsById = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, string> _userActiveCallIds = [];

    public void OnUserConnected(Guid userId, string connectionId)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("Kullanıcı kimliği boş olamaz.", nameof(userId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(connectionId);

        lock (_lock)
        {
            if (!_userConnections.TryGetValue(userId, out var connections))
            {
                connections = new HashSet<string>(StringComparer.Ordinal);
                _userConnections[userId] = connections;
            }

            connections.Add(connectionId);
        }
    }

    public EndedCallInfo? OnUserDisconnected(Guid userId, string connectionId)
    {
        if (userId == Guid.Empty || string.IsNullOrWhiteSpace(connectionId))
        {
            return null;
        }

        lock (_lock)
        {
            var remainingConnections = 0;
            if (_userConnections.TryGetValue(userId, out var connections))
            {
                connections.Remove(connectionId);
                remainingConnections = connections.Count;

                if (remainingConnections == 0)
                {
                    _userConnections.Remove(userId);
                }
            }

            if (!_userActiveCallIds.TryGetValue(userId, out var activeCallId) ||
                !_callsById.TryGetValue(activeCallId, out var session))
            {
                return null;
            }

            var isActiveCallConnection =
                (session.CallerId == userId &&
                 string.Equals(session.CallerConnectionId, connectionId, StringComparison.Ordinal)) ||
                (session.CalleeId == userId &&
                 string.Equals(session.CalleeConnectionId, connectionId, StringComparison.Ordinal));

            if (!isActiveCallConnection && remainingConnections > 0)
            {
                return null;
            }

            var otherParticipantId = session.GetOtherParticipantId(userId);
            RemoveCallInternal(session);
            return new EndedCallInfo(session.CallId, otherParticipantId);
        }
    }

    public bool TryCreateCall(
        Guid callerId,
        string callerConnectionId,
        Guid recipientId,
        string callType,
        out string callId,
        out string errorMessage)
    {
        callId = string.Empty;
        errorMessage = string.Empty;

        if (callerId == Guid.Empty || recipientId == Guid.Empty || string.IsNullOrWhiteSpace(callerConnectionId))
        {
            errorMessage = "Geçersiz arama katılımcısı veya bağlantı bilgisi.";
            return false;
        }

        if (callerId == recipientId)
        {
            errorMessage = "Kendinizi arayamazsınız.";
            return false;
        }

        var normalizedCallType = callType?.Trim().ToLowerInvariant();
        if (normalizedCallType is not (AudioCallType or VideoCallType))
        {
            errorMessage = "Geçersiz arama türü. Yalnızca 'audio' veya 'video' desteklenir.";
            return false;
        }

        lock (_lock)
        {
            if (_userActiveCallIds.ContainsKey(callerId))
            {
                errorMessage = "Zaten aktif bir aramanız bulunuyor.";
                return false;
            }

            if (!_userConnections.TryGetValue(recipientId, out var recipientConnections) ||
                recipientConnections.Count == 0)
            {
                errorMessage = "Kullanıcı şu anda çevrimiçi değil.";
                return false;
            }

            if (_userActiveCallIds.ContainsKey(recipientId))
            {
                errorMessage = "Kullanıcı başka bir görüşmede.";
                return false;
            }

            callId = Guid.NewGuid().ToString("N");
            var session = new CallSession(
                callId,
                callerId,
                callerConnectionId,
                recipientId,
                normalizedCallType);

            _callsById[callId] = session;
            _userActiveCallIds[callerId] = callId;
            _userActiveCallIds[recipientId] = callId;

            return true;
        }
    }

    public bool TryAcceptCall(
        string callId,
        Guid calleeId,
        string calleeConnectionId,
        out Guid callerId,
        out string errorMessage)
    {
        callerId = Guid.Empty;
        errorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(callId) || calleeId == Guid.Empty || string.IsNullOrWhiteSpace(calleeConnectionId))
        {
            errorMessage = "Geçersiz arama kabul isteği.";
            return false;
        }

        lock (_lock)
        {
            if (!_callsById.TryGetValue(callId, out var session))
            {
                errorMessage = "Arama bulunamadı veya sona ermiş.";
                return false;
            }

            if (session.CalleeId != calleeId)
            {
                errorMessage = "Bu aramayı kabul etme yetkiniz yok.";
                return false;
            }

            if (session.Status != CallStatus.Ringing)
            {
                errorMessage = "Bu arama artık çalma durumunda değil.";
                return false;
            }

            session.MarkAccepted(calleeConnectionId);
            callerId = session.CallerId;
            return true;
        }
    }

    public bool TryRejectCall(
        string callId,
        Guid calleeId,
        out Guid callerId,
        out string errorMessage)
    {
        callerId = Guid.Empty;
        errorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(callId) || calleeId == Guid.Empty)
        {
            errorMessage = "Geçersiz arama reddetme isteği.";
            return false;
        }

        lock (_lock)
        {
            if (!_callsById.TryGetValue(callId, out var session))
            {
                errorMessage = "Arama bulunamadı veya sona ermiş.";
                return false;
            }

            if (session.CalleeId != calleeId)
            {
                errorMessage = "Bu aramayı reddetme yetkiniz yok.";
                return false;
            }

            if (session.Status != CallStatus.Ringing)
            {
                errorMessage = "Yalnızca çalmakta olan bir arama reddedilebilir.";
                return false;
            }

            callerId = session.CallerId;
            RemoveCallInternal(session);
            return true;
        }
    }

    public bool TryEndCall(
        string callId,
        Guid userId,
        out Guid otherParticipantId,
        out string errorMessage)
    {
        otherParticipantId = Guid.Empty;
        errorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(callId) || userId == Guid.Empty)
        {
            errorMessage = "Geçersiz arama sonlandırma isteği.";
            return false;
        }

        lock (_lock)
        {
            if (!_callsById.TryGetValue(callId, out var session))
            {
                errorMessage = "Arama bulunamadı veya zaten sonlandırılmış.";
                return false;
            }

            if (!session.IsParticipant(userId))
            {
                errorMessage = "Bu aramayı sonlandırma yetkiniz yok.";
                return false;
            }

            otherParticipantId = session.GetOtherParticipantId(userId);
            RemoveCallInternal(session);
            return true;
        }
    }

    public bool TryGetOtherParticipant(
        string callId,
        Guid userId,
        out Guid otherParticipantId)
    {
        otherParticipantId = Guid.Empty;

        if (string.IsNullOrWhiteSpace(callId) || userId == Guid.Empty)
        {
            return false;
        }

        lock (_lock)
        {
            if (!_callsById.TryGetValue(callId, out var session) ||
                session.Status != CallStatus.Active ||
                !session.IsParticipant(userId))
            {
                return false;
            }

            otherParticipantId = session.GetOtherParticipantId(userId);
            return true;
        }
    }

    public void RemoveCallIfRinging(string callId)
    {
        if (string.IsNullOrWhiteSpace(callId))
        {
            return;
        }

        lock (_lock)
        {
            if (_callsById.TryGetValue(callId, out var session) && session.Status == CallStatus.Ringing)
            {
                RemoveCallInternal(session);
            }
        }
    }

    private void RemoveCallInternal(CallSession session)
    {
        _callsById.Remove(session.CallId);

        if (_userActiveCallIds.TryGetValue(session.CallerId, out var callerCallId) &&
            string.Equals(callerCallId, session.CallId, StringComparison.Ordinal))
        {
            _userActiveCallIds.Remove(session.CallerId);
        }

        if (_userActiveCallIds.TryGetValue(session.CalleeId, out var calleeCallId) &&
            string.Equals(calleeCallId, session.CallId, StringComparison.Ordinal))
        {
            _userActiveCallIds.Remove(session.CalleeId);
        }
    }

    private enum CallStatus
    {
        Ringing = 0,
        Active = 1
    }

    private sealed class CallSession
    {
        public CallSession(
            string callId,
            Guid callerId,
            string callerConnectionId,
            Guid calleeId,
            string callType)
        {
            CallId = callId;
            CallerId = callerId;
            CallerConnectionId = callerConnectionId;
            CalleeId = calleeId;
            CallType = callType;
            Status = CallStatus.Ringing;
        }

        public string CallId { get; }
        public Guid CallerId { get; }
        public string CallerConnectionId { get; }
        public Guid CalleeId { get; }
        public string? CalleeConnectionId { get; private set; }
        public string CallType { get; }
        public CallStatus Status { get; private set; }

        public bool IsParticipant(Guid userId) => CallerId == userId || CalleeId == userId;

        public Guid GetOtherParticipantId(Guid userId) => CallerId == userId ? CalleeId : CallerId;

        public void MarkAccepted(string calleeConnectionId)
        {
            Status = CallStatus.Active;
            CalleeConnectionId = calleeConnectionId;
        }
    }
}
