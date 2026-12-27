using Microsoft.EntityFrameworkCore;
using RechLee.Application.Abstractions.Persistence;
using RechLee.Application.Common;
using RechLee.Application.DTOs.Posts;
using RechLee.Domain.Entities;
using RechLee.Domain.Enums;

namespace RechLee.Infrastructure.Persistence.Repositories;

/// <summary>
/// Gönderi ve Reels akışları için AsNoTracking ve DTO projeksiyonu kullanan salt okunur repository.
/// </summary>
public sealed class PostReadRepository : IPostReadRepository
{
    private readonly AppDbContext _dbContext;

    public PostReadRepository(AppDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<CursorPagedResponse<PostDto>> GetFeedAsync(
        FeedType feedType,
        Guid? currentUserId,
        string? query,
        MediaType? mediaType,
        DateTimeOffset? cursorCreatedAt,
        Guid? cursorId,
        int limit,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Post> postsQuery = _dbContext.Posts.AsNoTracking();

        if (feedType == FeedType.Following && currentUserId.HasValue)
        {
            var viewerId = currentUserId.Value;
            postsQuery = postsQuery.Where(p => p.Author.Followers.Any(f => f.FollowerId == viewerId));
        }

        if (mediaType.HasValue)
        {
            var targetMediaType = mediaType.Value;
            postsQuery = postsQuery.Where(p => p.MediaType == targetMediaType);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var loweredQuery = query.Trim().ToLowerInvariant();
            postsQuery = postsQuery.Where(p =>
                (p.Caption != null && p.Caption.ToLower().Contains(loweredQuery)) ||
                p.Author.UserName.ToLower().Contains(loweredQuery) ||
                p.Author.DisplayName.ToLower().Contains(loweredQuery));
        }

        return await ExecuteCursorQueryAsync(
            postsQuery,
            currentUserId,
            cursorCreatedAt,
            cursorId,
            limit,
            cancellationToken);
    }

    public async Task<CursorPagedResponse<PostDto>> GetUserPostsAsync(
        Guid targetUserId,
        Guid? currentUserId,
        MediaType? mediaType,
        DateTimeOffset? cursorCreatedAt,
        Guid? cursorId,
        int limit,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Post> postsQuery = _dbContext.Posts
            .AsNoTracking()
            .Where(p => p.AuthorId == targetUserId);

        if (mediaType.HasValue)
        {
            var targetMediaType = mediaType.Value;
            postsQuery = postsQuery.Where(p => p.MediaType == targetMediaType);
        }

        return await ExecuteCursorQueryAsync(
            postsQuery,
            currentUserId,
            cursorCreatedAt,
            cursorId,
            limit,
            cancellationToken);
    }

    public async Task<PostDto?> GetByIdAsync(
        Guid postId,
        Guid? currentUserId,
        CancellationToken cancellationToken = default)
    {
        return await ProjectToPostDto(_dbContext.Posts.AsNoTracking().Where(p => p.Id == postId), currentUserId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static async Task<CursorPagedResponse<PostDto>> ExecuteCursorQueryAsync(
        IQueryable<Post> postsQuery,
        Guid? currentUserId,
        DateTimeOffset? cursorCreatedAt,
        Guid? cursorId,
        int limit,
        CancellationToken cancellationToken)
    {
        if (cursorCreatedAt.HasValue && cursorId.HasValue)
        {
            var cDate = cursorCreatedAt.Value;
            var cId = cursorId.Value;
            postsQuery = postsQuery.Where(p =>
                p.CreatedAt < cDate ||
                (p.CreatedAt == cDate && p.Id.CompareTo(cId) < 0));
        }

        var orderedQuery = postsQuery
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .Take(limit + 1);

        var items = await ProjectToPostDto(orderedQuery, currentUserId)
            .ToListAsync(cancellationToken);

        var hasMore = items.Count > limit;
        if (hasMore)
        {
            items.RemoveAt(items.Count - 1);
        }

        var nextCursor = hasMore && items.Count > 0
            ? CursorCodec.Encode(items[^1].CreatedAt, items[^1].Id)
            : null;

        return new CursorPagedResponse<PostDto>(items, nextCursor, hasMore);
    }

    private static IQueryable<PostDto> ProjectToPostDto(
        IQueryable<Post> query,
        Guid? currentUserId)
    {
        if (currentUserId.HasValue)
        {
            var viewerId = currentUserId.Value;
            return query.Select(p => new PostDto(
                p.Id,
                p.MediaType == MediaType.ReelsVideo ? nameof(MediaType.ReelsVideo) : nameof(MediaType.Photo),
                p.MediaUrl,
                p.ThumbnailUrl,
                p.Caption,
                p.DurationSeconds,
                p.AudioUrl,
                p.CreatedAt,
                new PostAuthorDto(
                    p.Author.Id,
                    p.Author.UserName,
                    p.Author.DisplayName,
                    p.Author.AvatarUrl,
                    p.Author.Followers.Any(f => f.FollowerId == viewerId)),
                new PostStatsDto(
                    p.LikeCount,
                    p.CommentCount,
                    p.Likes.Any(l => l.UserId == viewerId))));
        }

        return query.Select(p => new PostDto(
            p.Id,
            p.MediaType == MediaType.ReelsVideo ? nameof(MediaType.ReelsVideo) : nameof(MediaType.Photo),
            p.MediaUrl,
            p.ThumbnailUrl,
            p.Caption,
            p.DurationSeconds,
            p.AudioUrl,
            p.CreatedAt,
            new PostAuthorDto(
                p.Author.Id,
                p.Author.UserName,
                p.Author.DisplayName,
                p.Author.AvatarUrl,
                false),
            new PostStatsDto(
                p.LikeCount,
                p.CommentCount,
                false)));
    }
}
