using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RechLee.Domain.Entities;
using RechLee.Domain.Enums;
using RechLee.Infrastructure.Identity;

namespace RechLee.Infrastructure.Persistence.Seed;

/// <summary>
/// Rolleri, örnek kullanıcıları ve temel sosyal medya içeriklerini idempotent olarak oluşturur.
/// </summary>
public sealed class SeedData
{
    public const string AdminRoleName = "Admin";
    public const string UserRoleName = "User";

    private const string DefaultAdminEmail = "admin@rechlee.local";
    private const string DefaultAdminUserName = "admin";
    private const string DefaultUserEmail = "user@rechlee.local";
    private const string DefaultUserUserName = "rechlee_user";

    private static readonly Guid _seedReelsPostId = Guid.Parse("11111111-1111-1111-1111-111111111101");
    private static readonly Guid _seedPhotoPostId = Guid.Parse("11111111-1111-1111-1111-111111111102");
    private static readonly Guid _seedRootCommentId = Guid.Parse("22222222-2222-2222-2222-222222222201");
    private static readonly Guid _seedReplyCommentId = Guid.Parse("22222222-2222-2222-2222-222222222202");

    private readonly AppDbContext _dbContext;
    private readonly UserManager<AppUser> _userManager;
    private readonly RoleManager<IdentityRole<Guid>> _roleManager;
    private readonly SeedOptions _options;
    private readonly ILogger<SeedData> _logger;

    public SeedData(
        AppDbContext dbContext,
        UserManager<AppUser> userManager,
        RoleManager<IdentityRole<Guid>> roleManager,
        IOptions<SeedOptions> options,
        ILogger<SeedData> logger)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(userManager);
        ArgumentNullException.ThrowIfNull(roleManager);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        _dbContext = dbContext;
        _userManager = userManager;
        _roleManager = roleManager;
        _options = options.Value;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.AdminPassword) ||
            string.IsNullOrWhiteSpace(_options.UserPassword))
        {
            _logger.LogWarning(
                "SeedData atlandı: AdminPassword veya UserPassword yapılandırılmamış.");
            return;
        }

        var adminEmail = ResolveFallback(_options.AdminEmail, DefaultAdminEmail);
        var adminUserName = ResolveFallback(_options.AdminUserName, DefaultAdminUserName);
        var userEmail = ResolveFallback(_options.UserEmail, DefaultUserEmail);
        var userUserName = ResolveFallback(_options.UserUserName, DefaultUserUserName);

        IDbContextTransaction? transaction = null;
        if (_dbContext.Database.IsRelational())
        {
            transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        }

        try
        {
            var utcNow = DateTimeOffset.UtcNow;

            await EnsureRoleAsync(AdminRoleName);
            await EnsureRoleAsync(UserRoleName);

            var adminProfile = await EnsureUserWithProfileAsync(
                adminEmail,
                adminUserName,
                _options.AdminPassword,
                AdminRoleName,
                "RechLee Admin",
                "RechLee platform yöneticisi.",
                utcNow,
                cancellationToken);

            var userProfile = await EnsureUserWithProfileAsync(
                userEmail,
                userUserName,
                _options.UserPassword,
                UserRoleName,
                "RechLee Creator",
                "Reels ve fotoğraf paylaşımları.",
                utcNow.AddSeconds(1),
                cancellationToken);

            await EnsureSampleContentAsync(adminProfile, userProfile, utcNow, cancellationToken);

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            _logger.LogInformation("SeedData işlemi başarıyla tamamlandı.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SeedData işlemi sırasında hata oluştu.");
            if (transaction is not null)
            {
                await transaction.RollbackAsync(CancellationToken.None);
            }

            throw;
        }
        finally
        {
            if (transaction is not null)
            {
                await transaction.DisposeAsync();
            }
        }
    }

    private async Task EnsureRoleAsync(string roleName)
    {
        if (await _roleManager.RoleExistsAsync(roleName))
        {
            return;
        }

        var result = await _roleManager.CreateAsync(new IdentityRole<Guid>(roleName));
        if (!result.Succeeded)
        {
            var errors = string.Join(", ", result.Errors.Select(e => e.Code));
            throw new InvalidOperationException($"Rol oluşturulamadı ({roleName}): {errors}");
        }
    }

    private async Task<UserProfile> EnsureUserWithProfileAsync(
        string email,
        string userName,
        string password,
        string roleName,
        string displayName,
        string bio,
        DateTimeOffset createdAt,
        CancellationToken cancellationToken)
    {
        var user = await _userManager.FindByEmailAsync(email)
            ?? await _userManager.FindByNameAsync(userName);

        if (user is null)
        {
            user = new AppUser
            {
                Id = Guid.NewGuid(),
                UserName = userName,
                Email = email,
                EmailConfirmed = true
            };

            var createResult = await _userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                var errors = string.Join(", ", createResult.Errors.Select(e => e.Code));
                throw new InvalidOperationException($"Seed kullanıcısı oluşturulamadı ({userName}): {errors}");
            }
        }

        if (!await _userManager.IsInRoleAsync(user, roleName))
        {
            var addRoleResult = await _userManager.AddToRoleAsync(user, roleName);
            if (!addRoleResult.Succeeded)
            {
                var errors = string.Join(", ", addRoleResult.Errors.Select(e => e.Code));
                throw new InvalidOperationException($"Kullanıcı rolü atanamadı ({userName}): {errors}");
            }
        }

        var profile = await _dbContext.UserProfiles
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == user.Id, cancellationToken);

        if (profile is null)
        {
            profile = new UserProfile(
                user.Id,
                user.UserName ?? userName,
                displayName,
                bio,
                createdAt: createdAt);

            await _dbContext.UserProfiles.AddAsync(profile, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return profile;
    }

    private async Task EnsureSampleContentAsync(
        UserProfile adminProfile,
        UserProfile userProfile,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken)
    {
        var reelsPost = await _dbContext.Posts
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == _seedReelsPostId, cancellationToken);

        if (reelsPost is null)
        {
            reelsPost = new Post(
                adminProfile.Id,
                MediaType.ReelsVideo,
                "/media/videos/welcome-reel.mp4",
                thumbnailUrl: "/media/thumbnails/welcome-reel.jpg",
                caption: "RechLee'ye hoş geldiniz! İlk dikey Reels videosu.",
                durationSeconds: 15,
                id: _seedReelsPostId,
                createdAt: utcNow.AddMinutes(1));

            await _dbContext.Posts.AddAsync(reelsPost, cancellationToken);
        }

        var photoPost = await _dbContext.Posts
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == _seedPhotoPostId, cancellationToken);

        if (photoPost is null)
        {
            photoPost = new Post(
                userProfile.Id,
                MediaType.Photo,
                "/media/photos/welcome-photo.jpg",
                thumbnailUrl: null,
                caption: "RechLee üzerindeki ilk fotoğraf paylaşımı.",
                durationSeconds: null,
                id: _seedPhotoPostId,
                createdAt: utcNow.AddMinutes(2));

            await _dbContext.Posts.AddAsync(photoPost, cancellationToken);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        var rootComment = await _dbContext.Comments
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == _seedRootCommentId, cancellationToken);

        if (rootComment is null)
        {
            rootComment = new Comment(
                reelsPost.Id,
                userProfile.Id,
                "Harika bir başlangıç Reels videosu!",
                parentComment: null,
                id: _seedRootCommentId,
                createdAt: utcNow.AddMinutes(3));

            await _dbContext.Comments.AddAsync(rootComment, cancellationToken);
            reelsPost.IncrementCommentCount();
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        var replyExists = await _dbContext.Comments
            .IgnoreQueryFilters()
            .AnyAsync(x => x.Id == _seedReplyCommentId, cancellationToken);

        if (!replyExists)
        {
            var replyComment = new Comment(
                reelsPost.Id,
                adminProfile.Id,
                "Teşekkürler, keyifli seyirler!",
                parentComment: rootComment,
                id: _seedReplyCommentId,
                createdAt: utcNow.AddMinutes(4));

            await _dbContext.Comments.AddAsync(replyComment, cancellationToken);
            reelsPost.IncrementCommentCount();
        }

        var likeExists = await _dbContext.Likes
            .IgnoreQueryFilters()
            .AnyAsync(x => x.PostId == reelsPost.Id && x.UserId == userProfile.Id, cancellationToken);

        if (!likeExists)
        {
            var like = new Like(
                reelsPost.Id,
                userProfile.Id,
                createdAt: utcNow.AddMinutes(5));

            await _dbContext.Likes.AddAsync(like, cancellationToken);
            reelsPost.IncrementLikeCount();
        }

        var followExists = await _dbContext.Follows
            .IgnoreQueryFilters()
            .AnyAsync(
                x => x.FollowerId == userProfile.Id && x.FollowingId == adminProfile.Id,
                cancellationToken);

        if (!followExists)
        {
            var follow = new Follow(
                userProfile.Id,
                adminProfile.Id,
                createdAt: utcNow.AddMinutes(6));

            await _dbContext.Follows.AddAsync(follow, cancellationToken);
            userProfile.IncrementFollowingCount();
            adminProfile.IncrementFollowerCount();
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private static string ResolveFallback(string configuredValue, string fallbackValue)
    {
        return string.IsNullOrWhiteSpace(configuredValue)
            ? fallbackValue
            : configuredValue.Trim();
    }
}
