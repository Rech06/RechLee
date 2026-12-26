using System.IdentityModel.Tokens.Jwt;
using System.Linq.Expressions;
using Microsoft.Extensions.Options;
using RechLee.Application.Abstractions.Identity;
using RechLee.Application.Abstractions.Persistence;
using RechLee.Application.Common;
using RechLee.Application.Common.Exceptions;
using RechLee.Application.DTOs.Admin;
using RechLee.Application.Services.Admin;
using RechLee.Application.Services.Likes;
using RechLee.Domain.Common;
using RechLee.Domain.Entities;
using RechLee.Domain.Enums;
using RechLee.Infrastructure.Identity;
using RechLee.Infrastructure.Options;

namespace RechLee.Tests.UnitTests;

/// <summary>
/// LikeService, AdminService ve JwtTokenService davranışlarını doğrular.
/// </summary>
public sealed class LikeAndAdminAndJwtTests
{
    [Fact]
    public async Task LikeService_LikeAndUnlike_ShouldBeIdempotentAndMaintainLikeCount()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var post = new Post(Guid.NewGuid(), MediaType.Photo, "/api/v1/media/photos/a.jpg");
        var postRepo = new InMemoryPostRepo(post);
        var likeRepo = new InMemoryLikeRepo();
        var unitOfWork = new FakeUnitOfWork();

        var service = new LikeService(
            new StubCurrentUser(userId, "User"),
            postRepo,
            likeRepo,
            new PassthroughTxManager(),
            unitOfWork);

        // Act
        var firstLike = await service.LikePostAsync(post.Id);
        var duplicateLike = await service.LikePostAsync(post.Id);

        // Assert
        Assert.True(firstLike.IsLiked);
        Assert.Equal(1, firstLike.LikeCount);
        Assert.True(duplicateLike.IsLiked);
        Assert.Equal(1, duplicateLike.LikeCount);

        // Act
        var unlike = await service.UnlikePostAsync(post.Id);
        var duplicateUnlike = await service.UnlikePostAsync(post.Id);

        // Assert
        Assert.False(unlike.IsLiked);
        Assert.Equal(0, unlike.LikeCount);
        Assert.False(duplicateUnlike.IsLiked);
        Assert.Equal(0, duplicateUnlike.LikeCount);
    }

    [Fact]
    public async Task AdminService_ShouldEnforceAdminRoleAndAllowModerationDelete()
    {
        // Arrange
        var post = new Post(Guid.NewGuid(), MediaType.Photo, "/api/v1/media/photos/mod.jpg");
        var postRepo = new InMemoryPostRepo(post);
        var overview = new AdminOverviewDto(5, 3, 1, 2, 4, 6, 2);
        var unitOfWork = new FakeUnitOfWork();

        var anonAdminService = new AdminService(new StubCurrentUser(null, "User"), new StubAdminReadRepo(overview), postRepo, unitOfWork);
        var regularAdminService = new AdminService(new StubCurrentUser(Guid.NewGuid(), "User"), new StubAdminReadRepo(overview), postRepo, unitOfWork);
        var realAdminService = new AdminService(new StubCurrentUser(Guid.NewGuid(), "Admin"), new StubAdminReadRepo(overview), postRepo, unitOfWork);

        // Assert
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => anonAdminService.GetOverviewAsync());
        await Assert.ThrowsAsync<ForbiddenException>(() => regularAdminService.GetOverviewAsync());

        var result = await realAdminService.GetOverviewAsync();
        Assert.Equal(overview, result);

        await realAdminService.DeletePostAsync(post.Id);
        Assert.True(post.IsDeleted);
    }

    [Fact]
    public void JwtTokenService_ShouldGenerateValidShortLivedTokenAndDeterministicSha256Hash()
    {
        // Arrange
        var key = $"UnitTestJwtKey-{Guid.NewGuid():N}-{Guid.NewGuid():N}";
        var service = new JwtTokenService(Options.Create(new JwtOptions
        {
            Key = key,
            Issuer = "RechLee.API",
            Audience = "RechLee.Client",
            AccessTokenExpirationMinutes = 15,
            RefreshTokenExpirationDays = 7
        }));

        var userId = Guid.NewGuid();

        // Act
        var accessToken = service.GenerateAccessToken(userId, "alice", "alice@rechlee.local", ["User", "Admin"]);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(accessToken.Token);
        var rawRefresh1 = service.GenerateRefreshToken();
        var rawRefresh2 = service.GenerateRefreshToken();

        // Assert
        Assert.Equal(userId.ToString(), jwt.Subject);
        Assert.True(accessToken.ExpiresAt <= DateTimeOffset.UtcNow.AddMinutes(16));
        Assert.NotEqual(rawRefresh1, rawRefresh2);
        Assert.Equal(service.HashToken(rawRefresh1), service.HashToken(rawRefresh1));
        Assert.Equal(64, service.HashToken(rawRefresh1).Length);

        // Weak key rejected
        var weakService = new JwtTokenService(Options.Create(new JwtOptions { Key = "too-short" }));
        Assert.Throws<InvalidOperationException>(() =>
            weakService.GenerateAccessToken(userId, "alice", "alice@rechlee.local", ["User"]));
    }

    private sealed class StubCurrentUser(Guid? userId, string role) : ICurrentUserService
    {
        public Guid? UserId => userId;
        public string? UserName => userId.HasValue ? "user" : null;
        public bool IsAuthenticated => userId.HasValue;
        public bool IsInRole(string r) => IsAuthenticated && string.Equals(r, role, StringComparison.Ordinal);
    }

    private sealed class InMemoryPostRepo(Post post) : IGenericRepository<Post>
    {
        public Task<Post?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(post.Id == id && !post.IsDeleted ? post : null);

        public Task<Post?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default)
            => GetByIdAsync(id, cancellationToken);

        public Task<bool> ExistsAsync(Expression<Func<Post, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task<PagedResult<Post>> GetPagedAsync(int pageNumber, int pageSize, Expression<Func<Post, bool>>? predicate = null, CancellationToken cancellationToken = default)
            => Task.FromResult(new PagedResult<Post>([], 0, pageNumber, pageSize));

        public Task AddAsync(Post entity, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Update(Post entity) { }
        public void Remove(Post entity) { }
    }

    private sealed class InMemoryLikeRepo : ILikeRepository
    {
        private readonly List<Like> _likes = [];

        public Task<Like?> GetForUpdateAsync(Guid postId, Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult(_likes.FirstOrDefault(l => l.PostId == postId && l.UserId == userId));

        public Task AddAsync(Like like, CancellationToken cancellationToken = default)
        {
            _likes.Add(like);
            return Task.CompletedTask;
        }

        public void Remove(Like like) => _likes.Remove(like);
    }

    private sealed class StubAdminReadRepo(AdminOverviewDto dto) : IAdminReadRepository
    {
        public Task<AdminOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(dto);
    }

    private sealed class PassthroughTxManager : IDatabaseTransactionManager
    {
        public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken = default)
            => operation(cancellationToken);

        public Task<TResult> ExecuteInTransactionAsync<TResult>(Func<CancellationToken, Task<TResult>> operation, CancellationToken cancellationToken = default)
            => operation(cancellationToken);
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    }
}
