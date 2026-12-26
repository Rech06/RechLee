using RechLee.Application.DTOs.Comments;
using RechLee.Application.DTOs.Posts;
using RechLee.Domain.Entities;

namespace RechLee.Application.Abstractions.Persistence;

/// <summary>
/// Yorum listeleme ve tekil yorum projeksiyonu için salt okunur sorgu sözleşmesi.
/// </summary>
public interface ICommentReadRepository
{
    Task<CursorPagedResponse<CommentDto>> GetByPostIdAsync(
        Guid postId,
        DateTimeOffset? cursorCreatedAt,
        Guid? cursorId,
        int limit,
        CancellationToken cancellationToken = default);

    Task<CommentDto?> GetByIdAsync(
        Guid commentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Comment>> GetActiveRepliesForUpdateAsync(
        Guid parentCommentId,
        CancellationToken cancellationToken = default);
}
