using RechLee.Application.DTOs.Comments;
using RechLee.Application.DTOs.Posts;

namespace RechLee.Application.Services.Comments;

/// <summary>
/// Gönderi yorumları ve 1 seviye yanıt kullanım durumları.
/// </summary>
public interface ICommentService
{
    Task<CursorPagedResponse<CommentDto>> GetByPostIdAsync(
        Guid postId,
        string? cursor = null,
        int limit = 20,
        CancellationToken cancellationToken = default);

    Task<CommentDto> CreateAsync(
        Guid postId,
        CreateCommentRequest request,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        Guid commentId,
        CancellationToken cancellationToken = default);
}
