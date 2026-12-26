using Microsoft.EntityFrameworkCore;
using RechLee.Application.Abstractions.Persistence;
using RechLee.Application.Common;
using RechLee.Application.DTOs.Comments;
using RechLee.Application.DTOs.Posts;
using RechLee.Domain.Entities;

namespace RechLee.Infrastructure.Persistence.Repositories;

/// <summary>
/// Kök yorumlar ve 1. seviye yanıtları N+1 sorgu olmadan projekte eden repository.
/// </summary>
public sealed class CommentReadRepository : ICommentReadRepository
{
    private const int MaxRepliesPerRootComment = 20;
    private const int MaxTotalRepliesPerPage = 500;

    private readonly AppDbContext _dbContext;

    public CommentReadRepository(AppDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<CursorPagedResponse<CommentDto>> GetByPostIdAsync(
        Guid postId,
        DateTimeOffset? cursorCreatedAt,
        Guid? cursorId,
        int limit,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Comment> rootQuery = _dbContext.Comments
            .AsNoTracking()
            .Where(c => c.PostId == postId && c.ParentCommentId == null);

        if (cursorCreatedAt.HasValue && cursorId.HasValue)
        {
            var cDate = cursorCreatedAt.Value;
            var cId = cursorId.Value;
            rootQuery = rootQuery.Where(c =>
                c.CreatedAt > cDate ||
                (c.CreatedAt == cDate && c.Id.CompareTo(cId) > 0));
        }

        var rootItems = await rootQuery
            .OrderBy(c => c.CreatedAt)
            .ThenBy(c => c.Id)
            .Take(limit + 1)
            .Select(c => new
            {
                c.Id,
                c.PostId,
                c.Content,
                c.CreatedAt,
                Author = new CommentAuthorDto(
                    c.Author.Id,
                    c.Author.UserName,
                    c.Author.DisplayName,
                    c.Author.AvatarUrl)
            })
            .ToListAsync(cancellationToken);

        var hasMore = rootItems.Count > limit;
        if (hasMore)
        {
            rootItems.RemoveAt(rootItems.Count - 1);
        }

        if (rootItems.Count == 0)
        {
            return new CursorPagedResponse<CommentDto>([], null, false);
        }

        var rootIds = rootItems.Select(r => r.Id).ToArray();
        var maxReplies = Math.Clamp(rootIds.Length * MaxRepliesPerRootComment, 1, MaxTotalRepliesPerPage);
        var replies = await _dbContext.Comments
            .AsNoTracking()
            .Where(r => r.ParentCommentId.HasValue && rootIds.Contains(r.ParentCommentId.Value))
            .OrderBy(r => r.CreatedAt)
            .ThenBy(r => r.Id)
            .Take(maxReplies)
            .Select(r => new CommentReplyDto(
                r.Id,
                r.PostId,
                r.ParentCommentId!.Value,
                r.Content,
                r.CreatedAt,
                new CommentAuthorDto(
                    r.Author.Id,
                    r.Author.UserName,
                    r.Author.DisplayName,
                    r.Author.AvatarUrl)))
            .ToListAsync(cancellationToken);

        var repliesByParent = replies.ToLookup(r => r.ParentCommentId);

        var resultItems = rootItems
            .Select(r => new CommentDto(
                r.Id,
                r.PostId,
                r.Content,
                r.CreatedAt,
                r.Author,
                repliesByParent[r.Id].ToArray()))
            .ToArray();

        var nextCursor = hasMore
            ? CursorCodec.Encode(resultItems[^1].CreatedAt, resultItems[^1].Id)
            : null;

        return new CursorPagedResponse<CommentDto>(resultItems, nextCursor, hasMore);
    }

    public async Task<CommentDto?> GetByIdAsync(
        Guid commentId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Comments
            .AsNoTracking()
            .Where(c => c.Id == commentId)
            .Select(c => new CommentDto(
                c.Id,
                c.PostId,
                c.Content,
                c.CreatedAt,
                new CommentAuthorDto(
                    c.Author.Id,
                    c.Author.UserName,
                    c.Author.DisplayName,
                    c.Author.AvatarUrl),
                Array.Empty<CommentReplyDto>()))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Comment>> GetActiveRepliesForUpdateAsync(
        Guid parentCommentId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Comments
            .Where(c => c.ParentCommentId == parentCommentId)
            .ToListAsync(cancellationToken);
    }
}
