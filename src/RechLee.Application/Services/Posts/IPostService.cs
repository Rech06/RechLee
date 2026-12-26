using RechLee.Application.DTOs.Posts;
using RechLee.Domain.Enums;

namespace RechLee.Application.Services.Posts;

/// <summary>
/// Gönderi ve Reels akışı, oluşturma ve soft delete kullanım durumları.
/// </summary>
public interface IPostService
{
    Task<CursorPagedResponse<PostDto>> GetFeedAsync(
        FeedType feedType,
        string? query = null,
        MediaType? mediaType = null,
        string? cursor = null,
        int limit = 15,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResponse<PostDto>> GetReelsAsync(
        string? cursor = null,
        int limit = 15,
        CancellationToken cancellationToken = default);

    Task<PostDto> GetByIdAsync(
        Guid postId,
        CancellationToken cancellationToken = default);

    Task<PostDto> CreatePostAsync(
        CreatePostRequest request,
        CancellationToken cancellationToken = default);

    Task DeletePostAsync(
        Guid postId,
        CancellationToken cancellationToken = default);
}
