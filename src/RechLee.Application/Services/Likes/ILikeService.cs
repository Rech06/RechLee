using RechLee.Application.DTOs.Likes;

namespace RechLee.Application.Services.Likes;

/// <summary>
/// Gönderi beğenme ve beğeniyi geri alma kullanım durumları.
/// </summary>
public interface ILikeService
{
    Task<LikeStatusDto> LikePostAsync(
        Guid postId,
        CancellationToken cancellationToken = default);

    Task<LikeStatusDto> UnlikePostAsync(
        Guid postId,
        CancellationToken cancellationToken = default);
}
