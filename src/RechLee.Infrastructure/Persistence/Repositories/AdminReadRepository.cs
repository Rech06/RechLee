using Microsoft.EntityFrameworkCore;
using RechLee.Application.Abstractions.Persistence;
using RechLee.Application.DTOs.Admin;
using RechLee.Domain.Enums;

namespace RechLee.Infrastructure.Persistence.Repositories;

/// <summary>
/// Yönetim paneli sistem istatistiklerini salt okunur sorgularla üretir.
/// </summary>
public sealed class AdminReadRepository : IAdminReadRepository
{
    private readonly AppDbContext _dbContext;

    public AdminReadRepository(AppDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<AdminOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default)
    {
        var totalUsers = await _dbContext.UserProfiles.AsNoTracking().CountAsync(cancellationToken);
        var totalPosts = await _dbContext.Posts.AsNoTracking().CountAsync(cancellationToken);
        var totalReelsVideos = await _dbContext.Posts.AsNoTracking()
            .CountAsync(p => p.MediaType == MediaType.ReelsVideo, cancellationToken);
        var totalPhotos = await _dbContext.Posts.AsNoTracking()
            .CountAsync(p => p.MediaType == MediaType.Photo, cancellationToken);
        var totalComments = await _dbContext.Comments
            .AsNoTracking()
            .CountAsync(c => !c.Post.IsDeleted && !c.Author.IsDeleted, cancellationToken);
        var totalLikes = await _dbContext.Likes.AsNoTracking().CountAsync(cancellationToken);
        var totalFollows = await _dbContext.Follows.AsNoTracking().CountAsync(cancellationToken);

        return new AdminOverviewDto(
            totalUsers,
            totalPosts,
            totalReelsVideos,
            totalPhotos,
            totalComments,
            totalLikes,
            totalFollows);
    }
}
