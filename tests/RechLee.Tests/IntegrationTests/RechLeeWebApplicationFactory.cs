using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RechLee.API;
using RechLee.Infrastructure.Identity;
using RechLee.Infrastructure.Persistence;
using RechLee.Infrastructure.Persistence.Seed;

namespace RechLee.Tests.IntegrationTests;

/// <summary>
/// İzole InMemory veritabanı, geçici medya dizini ve test JWT ayarlarıyla WebApplicationFactory sağlar.
/// </summary>
public sealed class RechLeeWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"rechlee-integration-{Guid.NewGuid():N}";
    private readonly string _tempMediaRoot = Path.Combine(
        Path.GetTempPath(),
        $"rechlee-it-media-{Guid.NewGuid():N}");

    private readonly string _testJwtKey;
    private readonly int _authPermitLimit;
    private readonly int _writePermitLimit;

    public RechLeeWebApplicationFactory(
        string? jwtKeyOverride = null,
        int authPermitLimit = 500,
        int writePermitLimit = 500)
    {
        _testJwtKey = jwtKeyOverride ?? $"TestOnlyKey-{Guid.NewGuid():N}-{Guid.NewGuid():N}";
        _authPermitLimit = authPermitLimit;
        _writePermitLimit = writePermitLimit;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Microsoft.Extensions.Hosting.Environments.Development);

        builder.UseSetting("Jwt:Key", _testJwtKey);
        builder.UseSetting("Jwt:Issuer", "RechLee.API");
        builder.UseSetting("Jwt:Audience", "RechLee.Client");
        builder.UseSetting("Jwt:AccessTokenExpirationMinutes", "15");
        builder.UseSetting("Jwt:RefreshTokenExpirationDays", "7");
        builder.UseSetting("MediaStorage:RootPath", _tempMediaRoot);
        builder.UseSetting("RateLimiting:AuthPermitLimit", _authPermitLimit.ToString());
        builder.UseSetting("RateLimiting:AuthWindowSeconds", "60");
        builder.UseSetting("RateLimiting:WritePermitLimit", _writePermitLimit.ToString());
        builder.UseSetting("RateLimiting:WriteWindowSeconds", "60");

        builder.ConfigureServices(services =>
        {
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

            services.AddDbContext<AppDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));
        });
    }

    public async Task PromoteUserToAdminAsync(Guid userId)
    {
        using var scope = Services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

        if (!await roleManager.RoleExistsAsync(SeedData.AdminRoleName))
        {
            var roleResult = await roleManager.CreateAsync(new IdentityRole<Guid>(SeedData.AdminRoleName));
            Assert.True(roleResult.Succeeded);
        }

        var user = await userManager.FindByIdAsync(userId.ToString());
        Assert.NotNull(user);

        if (!await userManager.IsInRoleAsync(user, SeedData.AdminRoleName))
        {
            var addResult = await userManager.AddToRoleAsync(user, SeedData.AdminRoleName);
            Assert.True(addResult.Succeeded);
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing && Directory.Exists(_tempMediaRoot))
        {
            try
            {
                Directory.Delete(_tempMediaRoot, recursive: true);
            }
            catch (IOException)
            {
                // Geçici test dosyaları açık handle varsa test sürecini çökertmeden atlanır.
            }
        }
    }
}
