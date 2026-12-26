using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RechLee.Application.Abstractions.Persistence;
using RechLee.Domain.Entities;
using RechLee.Domain.Enums;
using RechLee.Infrastructure;
using RechLee.Infrastructure.Identity;
using RechLee.Infrastructure.Persistence;
using RechLee.Infrastructure.Persistence.Seed;

namespace RechLee.Tests;

/// <summary>
/// SeedData idempotency, parola zorunluluğu ve AddInfrastructure DI kayıtlarını doğrular.
/// </summary>
public sealed class SeedDataTests
{
    [Fact]
    public async Task SeedAsync_WhenPasswordsAreMissing_ShouldSkipSeedingAndLogWarning()
    {
        // Arrange
        var logger = new RecordingLogger<SeedData>();
        using var serviceProvider = BuildServiceProvider(
            databaseName: $"seed-skip-{Guid.NewGuid()}",
            configurationValues: new Dictionary<string, string?>
            {
                [$"{SeedOptions.SectionName}:AdminPassword"] = "",
                [$"{SeedOptions.SectionName}:UserPassword"] = ""
            },
            seedLogger: logger);

        using var scope = serviceProvider.CreateScope();
        var seedData = scope.ServiceProvider.GetRequiredService<SeedData>();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Act
        await seedData.SeedAsync();

        // Assert
        Assert.Empty(await dbContext.Roles.ToListAsync());
        Assert.Empty(await dbContext.Users.ToListAsync());
        Assert.Empty(await dbContext.UserProfiles.IgnoreQueryFilters().ToListAsync());
        Assert.Empty(await dbContext.Posts.IgnoreQueryFilters().ToListAsync());
        Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task SeedAsync_WhenPasswordsConfigured_ShouldCreateConsistentSharedPkDataAndRemainIdempotent()
    {
        // Arrange
        var adminPassword = $"Adm!{Guid.NewGuid():N}9a";
        var userPassword = $"Usr!{Guid.NewGuid():N}9b";
        var logger = new RecordingLogger<SeedData>();
        using var serviceProvider = BuildServiceProvider(
            databaseName: $"seed-valid-{Guid.NewGuid()}",
            configurationValues: new Dictionary<string, string?>
            {
                [$"{SeedOptions.SectionName}:AdminPassword"] = adminPassword,
                [$"{SeedOptions.SectionName}:UserPassword"] = userPassword
            },
            seedLogger: logger);

        // Act: İlk çalıştırma ve ardından idempotency doğrulaması için ikinci çalıştırma
        using (var firstScope = serviceProvider.CreateScope())
        {
            var seedData = firstScope.ServiceProvider.GetRequiredService<SeedData>();
            await seedData.SeedAsync();
        }

        using (var secondScope = serviceProvider.CreateScope())
        {
            var seedData = secondScope.ServiceProvider.GetRequiredService<SeedData>();
            await seedData.SeedAsync();
        }

        // Assert
        using var verifyScope = serviceProvider.CreateScope();
        var dbContext = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userManager = verifyScope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var roleManager = verifyScope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();

        Assert.True(await roleManager.RoleExistsAsync(SeedData.AdminRoleName));
        Assert.True(await roleManager.RoleExistsAsync(SeedData.UserRoleName));
        Assert.Equal(2, await dbContext.Roles.CountAsync());

        var users = await dbContext.Users.ToListAsync();
        var profiles = await dbContext.UserProfiles.ToListAsync();
        Assert.Equal(2, users.Count);
        Assert.Equal(2, profiles.Count);

        var adminUser = await userManager.FindByEmailAsync("admin@rechlee.local");
        var regularUser = await userManager.FindByEmailAsync("user@rechlee.local");
        Assert.NotNull(adminUser);
        Assert.NotNull(regularUser);
        Assert.Equal("admin", adminUser.UserName);
        Assert.Equal("rechlee_user", regularUser.UserName);
        Assert.True(await userManager.IsInRoleAsync(adminUser, SeedData.AdminRoleName));
        Assert.True(await userManager.IsInRoleAsync(regularUser, SeedData.UserRoleName));

        var adminProfile = profiles.Single(p => p.Id == adminUser.Id);
        var userProfile = profiles.Single(p => p.Id == regularUser.Id);
        Assert.Equal(1, adminProfile.FollowerCount);
        Assert.Equal(0, adminProfile.FollowingCount);
        Assert.Equal(0, userProfile.FollowerCount);
        Assert.Equal(1, userProfile.FollowingCount);

        var posts = await dbContext.Posts.ToListAsync();
        Assert.Equal(2, posts.Count);

        var reelsPost = posts.Single(p => p.MediaType == MediaType.ReelsVideo);
        var photoPost = posts.Single(p => p.MediaType == MediaType.Photo);
        Assert.Equal(1, reelsPost.LikeCount);
        Assert.Equal(2, reelsPost.CommentCount);
        Assert.Equal(0, photoPost.LikeCount);
        Assert.Equal(0, photoPost.CommentCount);

        var comments = await dbContext.Comments.ToListAsync();
        Assert.Equal(2, comments.Count);
        var rootComment = Assert.Single(comments, c => c.ParentCommentId is null);
        var replyComment = Assert.Single(comments, c => c.ParentCommentId == rootComment.Id);
        Assert.Equal(reelsPost.Id, rootComment.PostId);
        Assert.Equal(reelsPost.Id, replyComment.PostId);

        var like = Assert.Single(await dbContext.Likes.ToListAsync());
        Assert.Equal(reelsPost.Id, like.PostId);
        Assert.Equal(userProfile.Id, like.UserId);

        var follow = Assert.Single(await dbContext.Follows.ToListAsync());
        Assert.Equal(userProfile.Id, follow.FollowerId);
        Assert.Equal(adminProfile.Id, follow.FollowingId);

        Assert.DoesNotContain(logger.Entries, entry =>
            entry.Message.Contains(adminPassword, StringComparison.Ordinal) ||
            entry.Message.Contains(userPassword, StringComparison.Ordinal));
    }

    [Fact]
    public void AddInfrastructure_WhenDefaultConnectionIsEmpty_ShouldRegisterPersistenceAndIdentityPolicies()
    {
        // Arrange
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();

        // Act
        services.AddInfrastructure(configuration);
        using var serviceProvider = services.BuildServiceProvider();
        using var scope = serviceProvider.CreateScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var postRepo = scope.ServiceProvider.GetRequiredService<IGenericRepository<Post>>();
        var identityOptions = scope.ServiceProvider.GetRequiredService<IOptions<IdentityOptions>>().Value;

        // Assert
        Assert.NotNull(dbContext);
        Assert.Same(dbContext, unitOfWork);
        Assert.NotNull(postRepo);

        Assert.Equal(8, identityOptions.Password.RequiredLength);
        Assert.True(identityOptions.Password.RequireUppercase);
        Assert.True(identityOptions.Password.RequireLowercase);
        Assert.True(identityOptions.Password.RequireDigit);
        Assert.True(identityOptions.Password.RequireNonAlphanumeric);
        Assert.True(identityOptions.User.RequireUniqueEmail);
        Assert.Equal(5, identityOptions.Lockout.MaxFailedAccessAttempts);
        Assert.Equal(TimeSpan.FromMinutes(15), identityOptions.Lockout.DefaultLockoutTimeSpan);
    }

    private static ServiceProvider BuildServiceProvider(
        string databaseName,
        IDictionary<string, string?> configurationValues,
        ILogger<SeedData> seedLogger)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(configurationValues)
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(configuration);

        // Npgsql kayıtlarını InMemory test bağlamı ile değiştir
        var dbContextDescriptors = services
            .Where(d =>
                d.ServiceType == typeof(DbContextOptions<AppDbContext>) ||
                d.ServiceType == typeof(DbContextOptions) ||
                d.ServiceType.FullName?.Contains("DbContextOptionsConfiguration", StringComparison.Ordinal) == true)
            .ToList();

        foreach (var descriptor in dbContextDescriptors)
        {
            services.Remove(descriptor);
        }

        services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(databaseName));
        services.AddSingleton(seedLogger);

        return services.BuildServiceProvider();
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Entries.Add((logLevel, formatter(state, exception)));
        }
    }
}
