using Microsoft.EntityFrameworkCore;
using RechLee.Application.Abstractions.Persistence;
using RechLee.Domain.Entities;

namespace RechLee.Infrastructure.Persistence.Repositories;

/// <summary>
/// Gönderi beğenileri için hard-delete destekli repository implementasyonu.
/// </summary>
public sealed class LikeRepository : ILikeRepository
{
    private readonly AppDbContext _dbContext;

    public LikeRepository(AppDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<Like?> GetForUpdateAsync(
        Guid postId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Likes
            .FirstOrDefaultAsync(l => l.PostId == postId && l.UserId == userId, cancellationToken);
    }

    public async Task AddAsync(
        Like like,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(like);
        await _dbContext.Likes.AddAsync(like, cancellationToken);
    }

    public void Remove(Like like)
    {
        ArgumentNullException.ThrowIfNull(like);
        _dbContext.Likes.Remove(like);
    }
}
