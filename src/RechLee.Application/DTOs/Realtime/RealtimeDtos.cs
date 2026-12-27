namespace RechLee.Application.DTOs.Realtime;

/// <summary>
/// Bir sohbetin karşı tarafça okundu olarak işaretlendiğini bildiren gerçek zamanlı DTO.
/// </summary>
public sealed record MessagesReadNotificationDto(
    Guid ConversationId,
    Guid ReaderUserId,
    DateTimeOffset ReadAt);

/// <summary>
/// Gelen arama bildiriminde arayan kullanıcıyı özetleyen DTO.
/// </summary>
public sealed record CallCallerDto(
    Guid Id,
    string UserName,
    string DisplayName,
    string? AvatarUrl);

/// <summary>
/// Alıcıya iletilen gelen sesli/görüntülü arama bildirimi DTO'su.
/// </summary>
public sealed record IncomingCallDto(
    string CallId,
    CallCallerDto Caller,
    string CallType,
    DateTimeOffset StartedAt);

/// <summary>
/// Arama başlatma isteğinin başarılı sonucu olarak arayana dönülen DTO.
/// </summary>
public sealed record StartCallResultDto(
    string CallId,
    Guid RecipientId,
    string CallType);

/// <summary>
/// Aramanın alıcı tarafından kabul edildiğini bildiren DTO.
/// </summary>
public sealed record CallAcceptedDto(
    string CallId,
    Guid AcceptedByUserId);

/// <summary>
/// Aramanın reddedildiğini bildiren DTO.
/// </summary>
public sealed record CallRejectedDto(
    string CallId,
    string Reason);

/// <summary>
/// Aramanın sonlandırıldığını bildiren DTO.
/// </summary>
public sealed record CallEndedDto(
    string CallId,
    Guid EndedByUserId);

/// <summary>
/// WebRTC SDP Offer/Answer sinyali iletim DTO'su.
/// </summary>
public sealed record WebRtcSdpDto(
    string CallId,
    Guid FromUserId,
    string Sdp);

/// <summary>
/// WebRTC ICE aday sinyali iletim DTO'su.
/// </summary>
public sealed record WebRtcIceCandidateDto(
    string CallId,
    Guid FromUserId,
    string Candidate);
