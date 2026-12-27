using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using RechLee.Application.DTOs.Auth;
using RechLee.Application.DTOs.Posts;
using RechLee.Application.DTOs.Users;
using RechLee.Domain.Enums;
using RechLee.Infrastructure.Persistence.Seed;

namespace RechLee.Tests.IntegrationTests;

/// <summary>
/// Program.Main açılışındaki idempotent SeedData akışını WebApplicationFactory üzerinden doğrular.
/// </summary>
public sealed class StartupSeedIntegrationTests
{
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Startup_WhenSeedPasswordsConfigured_ShouldSeedUsersAndSamplePostsIdempotently()
    {
        // Arrange
        var adminPassword = $"Adm!{Guid.NewGuid():N}9a";
        var userPassword = $"Usr!{Guid.NewGuid():N}9b";

        using var baseFactory = new RechLeeWebApplicationFactory();
        using var configuredFactory = baseFactory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting($"{SeedOptions.SectionName}:AdminPassword", adminPassword);
            builder.UseSetting($"{SeedOptions.SectionName}:UserPassword", userPassword);
        });

        using var client = configuredFactory.CreateClient();

        // Act: İdempotentlik doğrulaması için açılış sonrası SeedAsync ikinci kez çalıştırılır
        using (var scope = configuredFactory.Services.CreateScope())
        {
            var seedData = scope.ServiceProvider.GetRequiredService<SeedData>();
            await seedData.SeedAsync();
        }

        // Assert: Her iki seed kullanıcısı da kendi rolleriyle giriş yapabilmeli
        var adminLoginResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("admin", adminPassword));
        Assert.Equal(HttpStatusCode.OK, adminLoginResponse.StatusCode);

        var adminAuth = await adminLoginResponse.Content.ReadFromJsonAsync<AuthResponse>(_jsonOptions);
        Assert.NotNull(adminAuth);
        Assert.Contains(SeedData.AdminRoleName, adminAuth.User.Roles);

        var userLoginResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("rechlee_user", userPassword));
        Assert.Equal(HttpStatusCode.OK, userLoginResponse.StatusCode);

        var userAuth = await userLoginResponse.Content.ReadFromJsonAsync<AuthResponse>(_jsonOptions);
        Assert.NotNull(userAuth);
        Assert.Contains(SeedData.UserRoleName, userAuth.User.Roles);

        // Assert: Örnek gönderi sayısı ve sayaçlar ikinci SeedAsync sonrası ikiye katlanmamalı
        var feedResponse = await client.GetAsync("/api/v1/posts");
        Assert.Equal(HttpStatusCode.OK, feedResponse.StatusCode);

        var feed = await feedResponse.Content.ReadFromJsonAsync<CursorPagedResponse<PostDto>>(_jsonOptions);
        Assert.NotNull(feed);
        Assert.Equal(2, feed.Items.Count);

        var reelsPost = Assert.Single(feed.Items, p => p.MediaType == nameof(MediaType.ReelsVideo));
        Assert.Equal(1, reelsPost.Stats.LikeCount);
        Assert.Equal(2, reelsPost.Stats.CommentCount);

        // Assert: Takipçi/takip edilen sayaçları tutarlı kalmalı
        var adminProfileResponse = await client.GetAsync("/api/v1/users/admin");
        Assert.Equal(HttpStatusCode.OK, adminProfileResponse.StatusCode);
        var adminProfile = await adminProfileResponse.Content.ReadFromJsonAsync<UserProfileDto>(_jsonOptions);
        Assert.NotNull(adminProfile);
        Assert.Equal(1, adminProfile.FollowerCount);
        Assert.Equal(0, adminProfile.FollowingCount);

        var userProfileResponse = await client.GetAsync("/api/v1/users/rechlee_user");
        Assert.Equal(HttpStatusCode.OK, userProfileResponse.StatusCode);
        var userProfile = await userProfileResponse.Content.ReadFromJsonAsync<UserProfileDto>(_jsonOptions);
        Assert.NotNull(userProfile);
        Assert.Equal(0, userProfile.FollowerCount);
        Assert.Equal(1, userProfile.FollowingCount);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("Adm!Only123", "")]
    [InlineData("", "Usr!Only123")]
    public async Task Startup_WhenSeedPasswordsMissingOrPartial_ShouldSkipSeedingWithoutError(
        string? adminPassword,
        string? userPassword)
    {
        // Arrange
        using var baseFactory = new RechLeeWebApplicationFactory();
        using var configuredFactory = baseFactory.WithWebHostBuilder(builder =>
        {
            if (adminPassword is not null)
            {
                builder.UseSetting($"{SeedOptions.SectionName}:AdminPassword", adminPassword);
            }

            if (userPassword is not null)
            {
                builder.UseSetting($"{SeedOptions.SectionName}:UserPassword", userPassword);
            }
        });

        // Act
        using var client = configuredFactory.CreateClient();
        var feedResponse = await client.GetAsync("/api/v1/posts");
        var loginResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("admin", string.IsNullOrWhiteSpace(adminPassword) ? "AnyPassword!123" : adminPassword));

        // Assert
        Assert.Equal(HttpStatusCode.OK, feedResponse.StatusCode);
        var feed = await feedResponse.Content.ReadFromJsonAsync<CursorPagedResponse<PostDto>>(_jsonOptions);
        Assert.NotNull(feed);
        Assert.Empty(feed.Items);

        Assert.Equal(HttpStatusCode.Unauthorized, loginResponse.StatusCode);
    }
}
