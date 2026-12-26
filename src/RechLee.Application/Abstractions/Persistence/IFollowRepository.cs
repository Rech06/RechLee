using RechLee.Domain.Entities;

namespace RechLee.Application.Abstractions.Persistence;

/// <summary>
/// Takip ilişkisi ekleme ve kaldırma (hard delete) veri erişim sözleşmesi.
/// </summary>
public interface IFollowRepository
{
    Task<Follow?> GetForUpdateAsync(
        Guid followerId,
        Guid followingId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        Follow follow,
        CancellationToken cancellationToken = default);

    void Remove(Follow follow);
}
