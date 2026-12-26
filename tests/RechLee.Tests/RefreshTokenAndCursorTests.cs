using Microsoft.EntityFrameworkCore;
using RechLee.Domain.Common;
using RechLee.Domain.Entities;
using RechLee.Infrastructure.Identity;
using RechLee.Infrastructure.Persistence;

namespace RechLee.Tests;

/// <summary>
/// RefreshToken domain kurallarını, EF Core yapılandırmasını ve Npgsql imleç sorgu çevirimini doğrular.
/// </summary>
public sealed class RefreshTokenAndCursorTests
{
    [Fact]
    public void RefreshToken_LifecycleAndInvariants_ShouldEnforceDomainRules()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var createdAt = DateTimeOffset.UtcNow;
        var expiresAt = createdAt.AddDays(7);

        // Act
        var token = new RefreshToken(userId, "HASH_VALUE_123", familyId, expiresAt, createdAt);

        // Assert: Active before expiry and revocation
        Assert.Equal(userId, token.UserId);
        Assert.Equal(familyId, token.TokenFamilyId);
        Assert.False(token.IsRevoked);
        Assert.False(token.IsExpired(createdAt.AddDays(1)));
        Assert.True(token.IsActive(createdAt.AddDays(1)));
        Assert.True(token.IsExpired(expiresAt));
        Assert.False(token.IsActive(expiresAt));

        // Act: Revoke idempotently
        var revokeTime = createdAt.AddMinutes(5);
        token.Revoke(revokeTime, "NEXT_HASH_456");
        token.Revoke(revokeTime.AddMinutes(1), "SHOULD_NOT_OVERWRITE");

        // Assert: Revoked state
        Assert.True(token.IsRevoked);
        Assert.False(token.IsActive(createdAt.AddMinutes(6)));
        Assert.Equal(revokeTime, token.RevokedAt);
        Assert.Equal("NEXT_HASH_456", token.ReplacedByTokenHash);

        // Assert: Domain invariants
        Assert.Throws<DomainException>(() => new RefreshToken(Guid.Empty, "HASH", familyId, expiresAt, createdAt));
        Assert.Throws<DomainException>(() => new RefreshToken(userId, "   ", familyId, expiresAt, createdAt));
        Assert.Throws<DomainException>(() => new RefreshToken(userId, "HASH", Guid.Empty, expiresAt, createdAt));
        Assert.Throws<DomainException>(() => new RefreshToken(userId, "HASH", familyId, createdAt, createdAt));
        Assert.Throws<DomainException>(() =>
            new RefreshToken(userId, new string('A', RefreshToken.TokenHashMaxLength + 1), familyId, expiresAt, createdAt));
    }

    [Fact]
    public void NpgsqlModel_ShouldConfigureRefreshTokenAndTranslateCursorQueries()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql()
            .Options;

        using var dbContext = new AppDbContext(options);

        // Act: Inspect RefreshToken model
        var entityType = dbContext.Model.FindEntityType(typeof(RefreshToken));
        Assert.NotNull(entityType);

        var hashIndex = entityType.GetIndexes()
            .Single(i => i.Properties.Select(p => p.Name).SequenceEqual([nameof(RefreshToken.TokenHash)]));
        Assert.True(hashIndex.IsUnique);

        var appUserFk = entityType.GetForeignKeys()
            .Single(fk => fk.PrincipalEntityType.ClrType == typeof(AppUser));
        Assert.Equal(DeleteBehavior.Restrict, appUserFk.DeleteBehavior);

        // Act: Verify Npgsql translates cursor pagination expressions without client-eval errors
        var cursorDate = DateTimeOffset.UtcNow;
        var cursorId = Guid.NewGuid();

        var postsSql = dbContext.Posts
            .AsNoTracking()
            .Where(p => p.CreatedAt < cursorDate || (p.CreatedAt == cursorDate && p.Id.CompareTo(cursorId) < 0))
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .Take(16)
            .ToQueryString();

        var commentsSql = dbContext.Comments
            .AsNoTracking()
            .Where(c => c.CreatedAt > cursorDate || (c.CreatedAt == cursorDate && c.Id.CompareTo(cursorId) > 0))
            .OrderBy(c => c.CreatedAt)
            .ThenBy(c => c.Id)
            .Take(21)
            .ToQueryString();

        // Assert
        Assert.Contains("ORDER BY", postsSql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("ORDER BY", commentsSql, StringComparison.OrdinalIgnoreCase);
    }
}
