using RechLee.Application.DTOs.Posts;
using RechLee.Domain.Enums;

namespace RechLee.Application.Abstractions.Persistence;

/// <summary>
/// Gönderi ve Reels akışı için salt okunur DTO projeksiyonlu sorgu sözleşmesi.
/// </summary>
public interface IPostReadRepository
{
    Task<CursorPagedResponse<PostDto>> GetFeedAsync(
        FeedType feedType,
        Guid? currentUserId,
        string? query,
        MediaType? mediaType,
        DateTimeOffset? cursorCreatedAt,
        Guid? cursorId,
        int limit,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResponse<PostDto>> GetUserPostsAsync(
        Guid targetUserId,
        Guid? currentUserId,
        MediaType? mediaType,
        DateTimeOffset? cursorCreatedAt,
        Guid? cursorId,
        int limit,
        CancellationToken cancellationToken = default);

    Task<PostDto?> GetByIdAsync(
        Guid postId,
        Guid? currentUserId,
        CancellationToken cancellationToken = default);
}
