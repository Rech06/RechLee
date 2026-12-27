using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using RechLee.Application.DTOs.Auth;
using RechLee.Application.DTOs.Posts;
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
        var adminPassword = $"Adm!{Guid.NewGuid():N}9a";
        var userPassword = $"Usr!{Guid.NewGuid():N}9b";

        using var baseFactory = new RechLeeWebApplicationFactory();
        using var configuredFactory = baseFactory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting($"{SeedOptions.SectionName}:AdminPassword", adminPassword);
            builder.UseSetting($"{SeedOptions.SectionName}:UserPassword", userPassword);
        });

        using var client = configuredFactory.CreateClient();

        // SeedData tarafından oluşturulan kullanıcıyla giriş yapılabilmeli
        var loginResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("admin", adminPassword));
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var auth = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>(_jsonOptions);
        Assert.NotNull(auth);
        Assert.Contains("Admin", auth.User.Roles);

        // Örnek gönderiler akışta görünmeli
        var feedResponse = await client.GetAsync("/api/v1/posts");
        Assert.Equal(HttpStatusCode.OK, feedResponse.StatusCode);

        var feed = await feedResponse.Content.ReadFromJsonAsync<CursorPagedResponse<PostDto>>(_jsonOptions);
        Assert.NotNull(feed);
        Assert.Equal(2, feed.Items.Count);
    }
}
