using Microsoft.EntityFrameworkCore;
using RechLee.Application.Abstractions.Persistence;
using RechLee.Domain.Entities;
using RechLee.Domain.Enums;
using RechLee.Infrastructure.Persistence;
using RechLee.Infrastructure.Persistence.Repositories;

namespace RechLee.Tests;

/// <summary>
/// GenericRepository ve IUnitOfWork davranışlarını doğrular.
/// </summary>
public sealed class GenericRepositoryTests
{
    [Fact]
    public async Task GetByIdAsync_ShouldReturnUntrackedEntity_WhileGetByIdForUpdateAsyncTracksEntity()
    {
        // Arrange
        await using var dbContext = CreateInMemoryDbContext();
        IUnitOfWork unitOfWork = dbContext;
        var repository = new GenericRepository<Post>(dbContext);

        var author = new UserProfile(Guid.NewGuid(), "repo_user", "Repo User");
        await dbContext.UserProfiles.AddAsync(author);

        var post = new Post(author.Id, MediaType.Photo, "/media/photos/repo.jpg", caption: "İlk");
        await repository.AddAsync(post);
        await unitOfWork.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        // Act
        var readOnlyPost = await repository.GetByIdAsync(post.Id);
        var trackedCountAfterReadOnly = dbContext.ChangeTracker.Entries<Post>().Count();
        var editablePost = await repository.GetByIdForUpdateAsync(post.Id);

        // Assert
        Assert.NotNull(readOnlyPost);
        Assert.Equal(0, trackedCountAfterReadOnly);
        Assert.NotNull(editablePost);
        Assert.Equal(EntityState.Unchanged, dbContext.Entry(editablePost).State);

        // Act: Update via tracked entity and save
        editablePost.UpdateCaption("Güncellendi");
        repository.Update(editablePost);
        await unitOfWork.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var updatedPost = await repository.GetByIdAsync(post.Id);
        Assert.NotNull(updatedPost);
        Assert.Equal("Güncellendi", updatedPost.Caption);
    }

    [Fact]
    public async Task ExistsAsyncAndRemove_ShouldReflectPersistedAndRemovedEntities()
    {
        // Arrange
        await using var dbContext = CreateInMemoryDbContext();
        IUnitOfWork unitOfWork = dbContext;
        var followRepository = new GenericRepository<Follow>(dbContext);

        var userA = new UserProfile(Guid.NewGuid(), "user_a", "User A");
        var userB = new UserProfile(Guid.NewGuid(), "user_b", "User B");
        await dbContext.UserProfiles.AddRangeAsync(userA, userB);

        var follow = new Follow(userA.Id, userB.Id);
        await followRepository.AddAsync(follow);
        await unitOfWork.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        // Act & Assert: Exists before remove
        var existsBeforeRemove = await followRepository.ExistsAsync(
            f => f.FollowerId == userA.Id && f.FollowingId == userB.Id);
        Assert.True(existsBeforeRemove);
        Assert.Empty(dbContext.ChangeTracker.Entries<Follow>());

        // Act & Assert: Remove and persist
        var trackedFollow = await followRepository.GetByIdForUpdateAsync(follow.Id);
        Assert.NotNull(trackedFollow);
        followRepository.Remove(trackedFollow);
        await unitOfWork.SaveChangesAsync();

        var existsAfterRemove = await followRepository.ExistsAsync(
            f => f.FollowerId == userA.Id && f.FollowingId == userB.Id);
        Assert.False(existsAfterRemove);
    }

    [Fact]
    public async Task GetPagedAsync_ShouldClampToMaxPageSizeAndOrderDeterministicallyByCreatedAtDescThenIdDesc()
    {
        // Arrange
        await using var dbContext = CreateInMemoryDbContext();
        IUnitOfWork unitOfWork = dbContext;
        var repository = new GenericRepository<Post>(dbContext);

        var author = new UserProfile(Guid.NewGuid(), "pager_user", "Pager User");
        await dbContext.UserProfiles.AddAsync(author);

        var baseTime = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
        var createdPosts = new List<Post>();

        for (var index = 0; index < 60; index++)
        {
            // Her 3 öğede aynı CreatedAt vererek ThenByDescending(Id) determinizmini zorla
            var timestamp = baseTime.AddMinutes(index / 3);
            var post = new Post(
                author.Id,
                MediaType.Photo,
                $"/media/photos/item-{index}.jpg",
                createdAt: timestamp);
            createdPosts.Add(post);
            await repository.AddAsync(post);
        }

        await unitOfWork.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var expectedOrder = createdPosts
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .Select(p => p.Id)
            .ToList();

        // Act
        var oversizedPage = await repository.GetPagedAsync(pageNumber: 0, pageSize: 200);
        var defaultSizedPage = await repository.GetPagedAsync(pageNumber: 2, pageSize: 0);
        var filteredPage = await repository.GetPagedAsync(
            pageNumber: 1,
            pageSize: 10,
            predicate: p => p.Id == expectedOrder[0]);

        // Assert
        Assert.Equal(GenericRepository<Post>.MaxPageSize, oversizedPage.PageSize);
        Assert.Equal(1, oversizedPage.PageNumber);
        Assert.Equal(60, oversizedPage.TotalCount);
        Assert.Equal(GenericRepository<Post>.MaxPageSize, oversizedPage.Items.Count);
        Assert.Equal(expectedOrder.Take(50), oversizedPage.Items.Select(x => x.Id));
        Assert.Empty(dbContext.ChangeTracker.Entries<Post>());

        Assert.Equal(GenericRepository<Post>.DefaultPageSize, defaultSizedPage.PageSize);
        Assert.Equal(2, defaultSizedPage.PageNumber);
        Assert.Equal(expectedOrder.Skip(20).Take(20), defaultSizedPage.Items.Select(x => x.Id));

        Assert.Equal(1, filteredPage.TotalCount);
        Assert.Single(filteredPage.Items);
        Assert.Equal(expectedOrder[0], filteredPage.Items[0].Id);
    }

    [Fact]
    public async Task GetPagedAsync_WhenPageNumberIsExtremelyLarge_ShouldNotOverflowAndReturnEmptyItems()
    {
        // Arrange
        await using var dbContext = CreateInMemoryDbContext();
        IUnitOfWork unitOfWork = dbContext;
        var repository = new GenericRepository<Post>(dbContext);

        var author = new UserProfile(Guid.NewGuid(), "overflow_user", "Overflow User");
        await dbContext.UserProfiles.AddAsync(author);

        var post = new Post(author.Id, MediaType.Photo, "/media/photos/single.jpg");
        await repository.AddAsync(post);
        await unitOfWork.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        // Act
        var result = await repository.GetPagedAsync(pageNumber: int.MaxValue, pageSize: 20);

        // Assert
        Assert.Empty(result.Items);
        Assert.Equal(1, result.TotalCount);
        Assert.Equal(int.MaxValue, result.PageNumber);
        Assert.Equal(20, result.PageSize);
    }

    private static AppDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"repo-test-{Guid.NewGuid()}")
            .Options;

        return new AppDbContext(options);
    }
}
