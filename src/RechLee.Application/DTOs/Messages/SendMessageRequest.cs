namespace RechLee.Application.DTOs.Messages;

/// <summary>
/// Başka bir kullanıcıya doğrudan mesaj gönderme isteği.
/// </summary>
public sealed record SendMessageRequest(
    Guid RecipientId,
    string Content);
