namespace RechLee.Application.DTOs.Messages;

/// <summary>
/// Kullanıcının tüm sohbetlerindeki toplam okunmamış mesaj sayısı.
/// </summary>
public sealed record UnreadMessagesCountDto(int UnreadCount);
