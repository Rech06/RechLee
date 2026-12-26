using Microsoft.EntityFrameworkCore;
using RechLee.Application.Abstractions.Persistence;
using RechLee.Application.Common;
using RechLee.Application.DTOs.Posts;
using RechLee.Application.DTOs.Users;
using RechLee.Domain.Entities;

namespace RechLee.Infrastructure.Persistence.Repositories;

/// <summary>
/// Kullanıcı profili, arama ve takipçi/takip listeleri için AsNoTracking projeksiyonlu repository.
/// </summary>
public sealed class UserReadRepository : IUserReadRepository
{
    private readonly AppDbContext _dbContext;

    public UserReadRepository(AppDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<CursorPagedResponse<UserSummaryDto>> SearchAsync(
        string? query,
        Guid? currentUserId,
        DateTimeOffset? cursorCreatedAt,
        Guid? cursorId,
        int limit,
        CancellationToken cancellationToken = default)
    {
        IQueryable<UserProfile> usersQuery = _dbContext.UserProfiles.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query))
        {
            var loweredQuery = query.Trim().ToLowerInvariant();
            usersQuery = usersQuery.Where(u =>
                u.UserName.ToLower().Contains(loweredQuery) ||
                u.DisplayName.ToLower().Contains(loweredQuery));
        }

        if (cursorCreatedAt.HasValue && cursorId.HasValue)
        {
            var cDate = cursorCreatedAt.Value;
            var cId = cursorId.Value;
            usersQuery = usersQuery.Where(u =>
                u.CreatedAt < cDate ||
                (u.CreatedAt == cDate && u.Id.CompareTo(cId) < 0));
        }

        var orderedQuery = usersQuery
            .OrderByDescending(u => u.CreatedAt)
            .ThenByDescending(u => u.Id)
            .Take(limit + 1);

        var rows = currentUserId.HasValue
            ? await ProjectProfilesWithCursor(orderedQuery, currentUserId.Value).ToListAsync(cancellationToken)
            : await ProjectProfilesWithCursor(orderedQuery, null).ToListAsync(cancellationToken);

        return BuildUserSummaryPage(rows, limit);
    }

    public async Task<UserProfileDto?> GetProfileByUsernameAsync(
        string userName,
        Guid? currentUserId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userName))
        {
            return null;
        }

        var loweredUserName = userName.Trim().ToLowerInvariant();
        var query = _dbContext.UserProfiles
            .AsNoTracking()
            .Where(u => u.UserName.ToLower() == loweredUserName);

        return await ProjectToUserProfileDto(query, currentUserId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<UserProfileDto?> GetProfileByIdAsync(
        Guid userId,
        Guid? currentUserId,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.UserProfiles
            .AsNoTracking()
            .Where(u => u.Id == userId);

        return await ProjectToUserProfileDto(query, currentUserId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<Guid?> GetUserIdByUsernameAsync(
        string userName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userName))
        {
            return null;
        }

        var loweredUserName = userName.Trim().ToLowerInvariant();
        return await _dbContext.UserProfiles
            .AsNoTracking()
            .Where(u => u.UserName.ToLower() == loweredUserName)
            .Select(u => (Guid?)u.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<CursorPagedResponse<UserSummaryDto>> GetFollowersAsync(
        Guid targetUserId,
        Guid? currentUserId,
        DateTimeOffset? cursorCreatedAt,
        Guid? cursorId,
        int limit,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Follow> followsQuery = _dbContext.Follows
            .AsNoTracking()
            .Where(f => f.FollowingId == targetUserId);

        if (cursorCreatedAt.HasValue && cursorId.HasValue)
        {
            var cDate = cursorCreatedAt.Value;
            var cId = cursorId.Value;
            followsQuery = followsQuery.Where(f =>
                f.CreatedAt < cDate ||
                (f.CreatedAt == cDate && f.Id.CompareTo(cId) < 0));
        }

        var orderedQuery = followsQuery
            .OrderByDescending(f => f.CreatedAt)
            .ThenByDescending(f => f.Id)
            .Take(limit + 1);

        var rows = currentUserId.HasValue
            ? await orderedQuery.Select(f => new CursorRow(
                f.CreatedAt,
                f.Id,
                new UserSummaryDto(
                    f.Follower.Id,
                    f.Follower.UserName,
                    f.Follower.DisplayName,
                    f.Follower.AvatarUrl,
                    f.Follower.Followers.Any(x => x.FollowerId == currentUserId.Value))))
                .ToListAsync(cancellationToken)
            : await orderedQuery.Select(f => new CursorRow(
                f.CreatedAt,
                f.Id,
                new UserSummaryDto(
                    f.Follower.Id,
                    f.Follower.UserName,
                    f.Follower.DisplayName,
                    f.Follower.AvatarUrl,
                    false)))
                .ToListAsync(cancellationToken);

        return BuildUserSummaryPage(rows, limit);
    }

    public async Task<CursorPagedResponse<UserSummaryDto>> GetFollowingAsync(
        Guid targetUserId,
        Guid? currentUserId,
        DateTimeOffset? cursorCreatedAt,
        Guid? cursorId,
        int limit,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Follow> followsQuery = _dbContext.Follows
            .AsNoTracking()
            .Where(f => f.FollowerId == targetUserId);

        if (cursorCreatedAt.HasValue && cursorId.HasValue)
        {
            var cDate = cursorCreatedAt.Value;
            var cId = cursorId.Value;
            followsQuery = followsQuery.Where(f =>
                f.CreatedAt < cDate ||
                (f.CreatedAt == cDate && f.Id.CompareTo(cId) < 0));
        }

        var orderedQuery = followsQuery
            .OrderByDescending(f => f.CreatedAt)
            .ThenByDescending(f => f.Id)
            .Take(limit + 1);

        var rows = currentUserId.HasValue
            ? await orderedQuery.Select(f => new CursorRow(
                f.CreatedAt,
                f.Id,
                new UserSummaryDto(
                    f.Following.Id,
                    f.Following.UserName,
                    f.Following.DisplayName,
                    f.Following.AvatarUrl,
                    f.Following.Followers.Any(x => x.FollowerId == currentUserId.Value))))
                .ToListAsync(cancellationToken)
            : await orderedQuery.Select(f => new CursorRow(
                f.CreatedAt,
                f.Id,
                new UserSummaryDto(
                    f.Following.Id,
                    f.Following.UserName,
                    f.Following.DisplayName,
                    f.Following.AvatarUrl,
                    false)))
                .ToListAsync(cancellationToken);

        return BuildUserSummaryPage(rows, limit);
    }

    private static IQueryable<UserProfileDto> ProjectToUserProfileDto(
        IQueryable<UserProfile> query,
        Guid? currentUserId)
    {
        if (currentUserId.HasValue)
        {
            var viewerId = currentUserId.Value;
            return query.Select(u => new UserProfileDto(
                u.Id,
                u.UserName,
                u.DisplayName,
                u.Bio,
                u.AvatarUrl,
                u.FollowerCount,
                u.FollowingCount,
                u.Posts.Count(p => !p.IsDeleted),
                u.Followers.Any(f => f.FollowerId == viewerId),
                u.CreatedAt));
        }

        return query.Select(u => new UserProfileDto(
            u.Id,
            u.UserName,
            u.DisplayName,
            u.Bio,
            u.AvatarUrl,
            u.FollowerCount,
            u.FollowingCount,
            u.Posts.Count(p => !p.IsDeleted),
            false,
            u.CreatedAt));
    }

    private static IQueryable<CursorRow> ProjectProfilesWithCursor(
        IQueryable<UserProfile> query,
        Guid? viewerId)
    {
        if (viewerId.HasValue)
        {
            var currentId = viewerId.Value;
            return query.Select(u => new CursorRow(
                u.CreatedAt,
                u.Id,
                new UserSummaryDto(
                    u.Id,
                    u.UserName,
                    u.DisplayName,
                    u.AvatarUrl,
                    u.Followers.Any(f => f.FollowerId == currentId))));
        }

        return query.Select(u => new CursorRow(
            u.CreatedAt,
            u.Id,
            new UserSummaryDto(
                u.Id,
                u.UserName,
                u.DisplayName,
                u.AvatarUrl,
                false)));
    }

    private static CursorPagedResponse<UserSummaryDto> BuildUserSummaryPage(
        List<CursorRow> rows,
        int limit)
    {
        var hasMore = rows.Count > limit;
        if (hasMore)
        {
            rows.RemoveAt(rows.Count - 1);
        }

        var items = rows.Select(r => r.Dto).ToArray();
        var nextCursor = hasMore && rows.Count > 0
            ? CursorCodec.Encode(rows[^1].CreatedAt, rows[^1].Id)
            : null;

        return new CursorPagedResponse<UserSummaryDto>(items, nextCursor, hasMore);
    }

    private sealed record CursorRow(DateTimeOffset CreatedAt, Guid Id, UserSummaryDto Dto);
}
