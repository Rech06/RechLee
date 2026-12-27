namespace RechLee.Application.DTOs.Posts;

/// <summary>
/// Reels videosu veya fotoğraf gönderisi için API yanıt DTO'su.
/// </summary>
public sealed record PostDto(
    Guid Id,
    string MediaType,
    string MediaUrl,
    string? ThumbnailUrl,
    string? Caption,
    int? DurationSeconds,
    string? AudioUrl,
    DateTimeOffset CreatedAt,
    PostAuthorDto Author,
    PostStatsDto Stats);
