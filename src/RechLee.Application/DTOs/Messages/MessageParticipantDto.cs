namespace RechLee.Application.DTOs.Messages;

/// <summary>
/// Doğrudan mesajlaşma (DM) sohbetindeki karşı taraf kullanıcı özeti.
/// </summary>
public sealed record MessageParticipantDto(
    Guid Id,
    string UserName,
    string DisplayName,
    string? AvatarUrl);
