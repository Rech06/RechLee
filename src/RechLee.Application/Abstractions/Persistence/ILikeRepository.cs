using RechLee.Domain.Entities;

namespace RechLee.Application.Abstractions.Persistence;

/// <summary>
/// Gönderi beğenisi ekleme ve kaldırma (hard delete) veri erişim sözleşmesi.
/// </summary>
public interface ILikeRepository
{
    Task<Like?> GetForUpdateAsync(
        Guid postId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        Like like,
        CancellationToken cancellationToken = default);

    void Remove(Like like);
}
