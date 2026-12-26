using Microsoft.EntityFrameworkCore;
using RechLee.Application.Abstractions.Persistence;
using RechLee.Domain.Entities;

namespace RechLee.Infrastructure.Persistence.Repositories;

/// <summary>
/// Takip ilişkileri için hard-delete destekli repository implementasyonu.
/// </summary>
public sealed class FollowRepository : IFollowRepository
{
    private readonly AppDbContext _dbContext;

    public FollowRepository(AppDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<Follow?> GetForUpdateAsync(
        Guid followerId,
        Guid followingId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Follows
            .FirstOrDefaultAsync(
                f => f.FollowerId == followerId && f.FollowingId == followingId,
                cancellationToken);
    }

    public async Task AddAsync(
        Follow follow,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(follow);
        await _dbContext.Follows.AddAsync(follow, cancellationToken);
    }

    public void Remove(Follow follow)
    {
        ArgumentNullException.ThrowIfNull(follow);
        _dbContext.Follows.Remove(follow);
    }
}
