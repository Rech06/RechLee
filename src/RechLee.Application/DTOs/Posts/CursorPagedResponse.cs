namespace RechLee.Application.DTOs.Posts;

/// <summary>
/// İmleç (cursor) tabanlı sayfalama yanıtı.
/// </summary>
public sealed record CursorPagedResponse<T>(
    IReadOnlyList<T> Items,
    string? NextCursor,
    bool HasMore);
