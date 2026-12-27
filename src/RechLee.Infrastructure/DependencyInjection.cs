using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RechLee.Application.Abstractions.Identity;
using RechLee.Application.Abstractions.Media;
using RechLee.Application.Abstractions.Persistence;
using RechLee.Infrastructure.Identity;
using RechLee.Infrastructure.Media;
using RechLee.Infrastructure.Options;
using RechLee.Infrastructure.Persistence;
using RechLee.Infrastructure.Persistence.Repositories;
using RechLee.Infrastructure.Persistence.Seed;

namespace RechLee.Infrastructure;

/// <summary>
/// Altyapı katmanı servislerini DI konteynerine kaydeder.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.Configure<SeedOptions>(configuration.GetSection(SeedOptions.SectionName));
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<MediaStorageOptions>(configuration.GetSection(MediaStorageOptions.SectionName));
        services.Configure<CloudinaryOptions>(configuration.GetSection(CloudinaryOptions.SectionName));

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        services.AddDbContext<AppDbContext>(options =>
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                options.UseNpgsql();
            }
            else
            {
                options.UseNpgsql(connectionString);
            }
        });

        services.AddIdentity<AppUser, IdentityRole<Guid>>(options =>
            {
                options.Password.RequiredLength = 8;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireDigit = true;
                options.Password.RequireNonAlphanumeric = true;

                options.User.RequireUniqueEmail = true;

                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        services.AddScoped<IUnitOfWork>(serviceProvider => serviceProvider.GetRequiredService<AppDbContext>());
        services.AddScoped<IDatabaseTransactionManager, EfDatabaseTransactionManager>();
        services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));

        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IPostReadRepository, PostReadRepository>();
        services.AddScoped<ICommentReadRepository, CommentReadRepository>();
        services.AddScoped<IUserReadRepository, UserReadRepository>();
        services.AddScoped<IAdminReadRepository, AdminReadRepository>();
        services.AddScoped<ILikeRepository, LikeRepository>();
        services.AddScoped<IFollowRepository, FollowRepository>();
        services.AddScoped<IMessageReadRepository, MessageReadRepository>();

        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<ITokenService, JwtTokenService>();
        services.AddScoped<IIdentityService, IdentityService>();

        var cloudinaryOptions = configuration
            .GetSection(CloudinaryOptions.SectionName)
            .Get<CloudinaryOptions>() ?? new CloudinaryOptions();

        if (!string.IsNullOrWhiteSpace(cloudinaryOptions.CloudName))
        {
            if (string.IsNullOrWhiteSpace(cloudinaryOptions.ApiKey) ||
                string.IsNullOrWhiteSpace(cloudinaryOptions.ApiSecret))
            {
                throw new InvalidOperationException(
                    "Cloudinary:CloudName yapılandırıldığında Cloudinary:ApiKey ve Cloudinary:ApiSecret zorunludur.");
            }

            services.AddSingleton<ICloudinaryGateway, CloudinaryGateway>();
            services.AddSingleton<IMediaStorageService, CloudinaryMediaStorageService>();
        }
        else
        {
            services.AddSingleton<IMediaStorageService, MagicByteMediaStorageService>();
        }

        services.AddScoped<SeedData>();

        return services;
    }
}
