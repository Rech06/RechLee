using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using RechLee.API.Services;
using RechLee.Application.Abstractions.Persistence;
using RechLee.Application.DTOs.Realtime;

namespace RechLee.API.Hubs;

/// <summary>
/// Gerçek zamanlı DM bildirimleri ve WebRTC sesli/görüntülü arama sinyalleşme Hub'ı.
/// </summary>
[Authorize]
public sealed class ChatHub : Hub
{
    private const int MaxSdpLength = 65_536;
    private const int MaxIceCandidateLength = 8_192;

    private readonly IUserReadRepository _userReadRepository;
    private readonly ICallSessionManager _callSessionManager;
    private readonly ILogger<ChatHub> _logger;

    public ChatHub(
        IUserReadRepository userReadRepository,
        ICallSessionManager callSessionManager,
        ILogger<ChatHub> logger)
    {
        ArgumentNullException.ThrowIfNull(userReadRepository);
        ArgumentNullException.ThrowIfNull(callSessionManager);
        ArgumentNullException.ThrowIfNull(logger);

        _userReadRepository = userReadRepository;
        _callSessionManager = callSessionManager;
        _logger = logger;
    }

    public override async Task OnConnectedAsync()
    {
        var currentUserId = RequireCurrentUserId();
        _callSessionManager.OnUserConnected(currentUserId, Context.ConnectionId);

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (TryGetAuthenticatedUserId(out var currentUserId))
        {
            var endedCall = _callSessionManager.OnUserDisconnected(currentUserId, Context.ConnectionId);
            if (endedCall is not null)
            {
                try
                {
                    await Clients.User(endedCall.OtherParticipantId.ToString()).SendAsync(
                        "CallEnded",
                        new CallEndedDto(endedCall.CallId, currentUserId),
                        CancellationToken.None);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(
                        ex,
                        "Bağlantı kopması sonrası CallEnded bildirimi gönderilemedi. CallId: {CallId}, UserId: {UserId}",
                        endedCall.CallId,
                        currentUserId);
                }
            }
        }

        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// Belirtilen çevrimiçi kullanıcıya sesli veya görüntülü WebRTC araması başlatır.
    /// </summary>
    public async Task<StartCallResultDto> StartCall(Guid recipientId, string callType)
    {
        var currentUserId = RequireCurrentUserId();

        if (recipientId == Guid.Empty)
        {
            throw new HubException("Geçersiz alıcı kimliği.");
        }

        if (recipientId == currentUserId)
        {
            throw new HubException("Kendinizi arayamazsınız.");
        }

        var normalizedCallType = callType?.Trim().ToLowerInvariant() ?? string.Empty;
        if (normalizedCallType is not (CallSessionManager.AudioCallType or CallSessionManager.VideoCallType))
        {
            throw new HubException("Geçersiz arama türü. Yalnızca 'audio' veya 'video' desteklenir.");
        }

        var recipientProfile = await _userReadRepository.GetProfileByIdAsync(
            recipientId,
            currentUserId,
            Context.ConnectionAborted);

        if (recipientProfile is null)
        {
            throw new HubException("Aramak istediğiniz kullanıcı bulunamadı.");
        }

        var callerProfile = await _userReadRepository.GetProfileByIdAsync(
            currentUserId,
            currentUserId,
            Context.ConnectionAborted);

        if (callerProfile is null)
        {
            throw new HubException("Oturum profili bulunamadı.");
        }

        if (!_callSessionManager.TryCreateCall(
            currentUserId,
            Context.ConnectionId,
            recipientId,
            normalizedCallType,
            out var callId,
            out var errorMessage))
        {
            throw new HubException(errorMessage);
        }

        var incomingCall = new IncomingCallDto(
            callId,
            new CallCallerDto(
                callerProfile.Id,
                callerProfile.UserName,
                callerProfile.DisplayName,
                callerProfile.AvatarUrl),
            normalizedCallType,
            DateTimeOffset.UtcNow);

        try
        {
            await Clients.User(recipientId.ToString()).SendAsync(
                "IncomingCall",
                incomingCall,
                Context.ConnectionAborted);
        }
        catch (Exception ex)
        {
            _callSessionManager.RemoveCallIfRinging(callId);
            _logger.LogWarning(
                ex,
                "Gelen arama bildirimi gönderilemedi. CallId: {CallId}, CallerId: {CallerId}, RecipientId: {RecipientId}",
                callId,
                currentUserId,
                recipientId);
            throw new HubException("Arama bildirimi alıcıya iletilemedi.");
        }

        return new StartCallResultDto(callId, recipientId, normalizedCallType);
    }

    /// <summary>
    /// Gelen aramayı kabul eder ve arayan tarafa bildirir.
    /// </summary>
    public async Task AcceptCall(string callId)
    {
        var currentUserId = RequireCurrentUserId();

        if (!_callSessionManager.TryAcceptCall(
            callId,
            currentUserId,
            Context.ConnectionId,
            out var callerId,
            out var errorMessage))
        {
            throw new HubException(errorMessage);
        }

        await Clients.User(callerId.ToString()).SendAsync(
            "CallAccepted",
            new CallAcceptedDto(callId, currentUserId),
            Context.ConnectionAborted);
    }

    /// <summary>
    /// Gelen aramayı reddeder ve arayan tarafa bildirir.
    /// </summary>
    public async Task RejectCall(string callId)
    {
        var currentUserId = RequireCurrentUserId();

        if (!_callSessionManager.TryRejectCall(
            callId,
            currentUserId,
            out var callerId,
            out var errorMessage))
        {
            throw new HubException(errorMessage);
        }

        await Clients.User(callerId.ToString()).SendAsync(
            "CallRejected",
            new CallRejectedDto(callId, "Arama reddedildi."),
            Context.ConnectionAborted);
    }

    /// <summary>
    /// Aktif veya çalmakta olan aramayı sonlandırır ve karşı tarafa bildirir.
    /// </summary>
    public async Task EndCall(string callId)
    {
        var currentUserId = RequireCurrentUserId();

        if (!_callSessionManager.TryEndCall(
            callId,
            currentUserId,
            out var otherParticipantId,
            out var errorMessage))
        {
            throw new HubException(errorMessage);
        }

        await Clients.User(otherParticipantId.ToString()).SendAsync(
            "CallEnded",
            new CallEndedDto(callId, currentUserId),
            Context.ConnectionAborted);
    }

    /// <summary>
    /// Aktif aramadaki karşı tarafa WebRTC SDP Offer gönderir.
    /// </summary>
    public Task SendOffer(string callId, string sdp)
    {
        return ForwardSdpSignalAsync(callId, sdp, "ReceiveOffer", "SDP Offer");
    }

    /// <summary>
    /// Aktif aramadaki karşı tarafa WebRTC SDP Answer gönderir.
    /// </summary>
    public Task SendAnswer(string callId, string sdp)
    {
        return ForwardSdpSignalAsync(callId, sdp, "ReceiveAnswer", "SDP Answer");
    }

    /// <summary>
    /// Aktif aramadaki karşı tarafa WebRTC ICE adayı gönderir.
    /// </summary>
    public async Task SendIceCandidate(string callId, string candidate)
    {
        var (currentUserId, otherParticipantId) = ValidateSignalAndGetParticipants(
            callId,
            candidate,
            MaxIceCandidateLength,
            "ICE adayı");

        await Clients.User(otherParticipantId.ToString()).SendAsync(
            "ReceiveIceCandidate",
            new WebRtcIceCandidateDto(callId, currentUserId, candidate),
            Context.ConnectionAborted);
    }

    private async Task ForwardSdpSignalAsync(
        string callId,
        string sdp,
        string clientMethodName,
        string fieldLabel)
    {
        var (currentUserId, otherParticipantId) = ValidateSignalAndGetParticipants(
            callId,
            sdp,
            MaxSdpLength,
            fieldLabel);

        await Clients.User(otherParticipantId.ToString()).SendAsync(
            clientMethodName,
            new WebRtcSdpDto(callId, currentUserId, sdp),
            Context.ConnectionAborted);
    }

    private (Guid CurrentUserId, Guid OtherParticipantId) ValidateSignalAndGetParticipants(
        string callId,
        string payload,
        int maxLength,
        string fieldLabel)
    {
        var currentUserId = RequireCurrentUserId();

        if (string.IsNullOrWhiteSpace(callId))
        {
            throw new HubException("Arama kimliği boş olamaz.");
        }

        if (string.IsNullOrWhiteSpace(payload) || payload.Length > maxLength)
        {
            throw new HubException($"{fieldLabel} geçersiz veya izin verilen boyutu ({maxLength}) aşıyor.");
        }

        if (!_callSessionManager.TryGetOtherParticipant(callId, currentUserId, out var otherParticipantId))
        {
            throw new HubException("Bu arama oturumunda sinyal gönderme yetkiniz yok.");
        }

        return (currentUserId, otherParticipantId);
    }

    private Guid RequireCurrentUserId()
    {
        if (!TryGetAuthenticatedUserId(out var userId))
        {
            throw new HubException("Oturum doğrulanamadı.");
        }

        return userId;
    }

    private bool TryGetAuthenticatedUserId(out Guid userId)
    {
        userId = Guid.Empty;
        return Guid.TryParse(Context.UserIdentifier, out userId) && userId != Guid.Empty;
    }
}
