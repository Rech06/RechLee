using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RechLee.Application.Abstractions.Identity;
using RechLee.Application.Abstractions.Persistence;
using RechLee.Application.Common.Exceptions;
using RechLee.Application.DTOs.Auth;
using RechLee.Domain.Entities;
using RechLee.Infrastructure.Persistence;
using RechLee.Infrastructure.Persistence.Seed;

namespace RechLee.Infrastructure.Identity;

/// <summary>
/// ASP.NET Core Identity ile UserProfile varlığını ortak Guid PK üzerinden senkron yönetir.
/// </summary>
public sealed class IdentityService : IIdentityService
{
    private readonly UserManager<AppUser> _userManager;
    private readonly RoleManager<IdentityRole<Guid>> _roleManager;
    private readonly AppDbContext _dbContext;
    private readonly IDatabaseTransactionManager _transactionManager;
    private readonly ILogger<IdentityService> _logger;

    public IdentityService(
        UserManager<AppUser> userManager,
        RoleManager<IdentityRole<Guid>> roleManager,
        AppDbContext dbContext,
        IDatabaseTransactionManager transactionManager,
        ILogger<IdentityService> logger)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _dbContext = dbContext;
        _transactionManager = transactionManager;
        _logger = logger;
    }

    public async Task<AuthUserDto> RegisterAsync(
        string userName,
        string email,
        string displayName,
        string password,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = email.Trim();
        var normalizedUserName = userName.Trim();

        var existingByEmail = await _userManager.FindByEmailAsync(normalizedEmail);
        if (existingByEmail is not null)
        {
            throw new ConflictException("Bu e-posta adresi zaten kullanılıyor.", "EMAIL_TAKEN");
        }

        var existingByUserName = await _userManager.FindByNameAsync(normalizedUserName);
        if (existingByUserName is not null)
        {
            throw new ConflictException("Bu kullanıcı adı zaten kullanılıyor.", "USERNAME_TAKEN");
        }

        var loweredUserName = normalizedUserName.ToLowerInvariant();
        var profileNameExists = await _dbContext.UserProfiles
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(p => p.UserName.ToLower() == loweredUserName, cancellationToken);

        if (profileNameExists)
        {
            throw new ConflictException("Bu kullanıcı adı zaten kullanılıyor.", "USERNAME_TAKEN");
        }

        return await _transactionManager.ExecuteInTransactionAsync(async ct =>
        {
            await EnsureDefaultUserRoleExistsAsync();

            var appUser = new AppUser
            {
                Id = Guid.NewGuid(),
                UserName = normalizedUserName,
                Email = normalizedEmail
            };

            var createResult = await _userManager.CreateAsync(appUser, password);
            if (!createResult.Succeeded)
            {
                ThrowIdentityFailure(createResult);
            }

            var addRoleResult = await _userManager.AddToRoleAsync(appUser, SeedData.UserRoleName);
            if (!addRoleResult.Succeeded)
            {
                ThrowIdentityFailure(addRoleResult);
            }

            var profile = new UserProfile(
                appUser.Id,
                normalizedUserName,
                displayName);

            await _dbContext.UserProfiles.AddAsync(profile, ct);
            await _dbContext.SaveChangesAsync(ct);

            _logger.LogInformation("New user registered with UserId {UserId}", appUser.Id);

            return new AuthUserDto(
                appUser.Id,
                profile.UserName,
                appUser.Email ?? normalizedEmail,
                profile.DisplayName,
                profile.AvatarUrl,
                [SeedData.UserRoleName]);
        }, cancellationToken);
    }

    public async Task<AuthUserDto> ValidateCredentialsAsync(
        string emailOrUserName,
        string password,
        CancellationToken cancellationToken = default)
    {
        var identifier = emailOrUserName.Trim();
        var appUser = await _userManager.FindByEmailAsync(identifier)
            ?? await _userManager.FindByNameAsync(identifier);

        if (appUser is null)
        {
            throw new UnauthorizedAccessException("Geçersiz kullanıcı adı/e-posta veya parola.");
        }

        if (await _userManager.IsLockedOutAsync(appUser))
        {
            throw new ForbiddenException(
                "Çok fazla başarısız giriş denemesi nedeniyle hesabınız geçici olarak kilitlendi.",
                "ACCOUNT_LOCKED");
        }

        var passwordValid = await _userManager.CheckPasswordAsync(appUser, password);
        if (!passwordValid)
        {
            await _userManager.AccessFailedAsync(appUser);
            if (await _userManager.IsLockedOutAsync(appUser))
            {
                throw new ForbiddenException(
                    "Çok fazla başarısız giriş denemesi nedeniyle hesabınız geçici olarak kilitlendi.",
                    "ACCOUNT_LOCKED");
            }

            throw new UnauthorizedAccessException("Geçersiz kullanıcı adı/e-posta veya parola.");
        }

        await _userManager.ResetAccessFailedCountAsync(appUser);

        var profile = await _dbContext.UserProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == appUser.Id, cancellationToken)
            ?? throw new UnauthorizedAccessException("Kullanıcı profili bulunamadı veya devre dışı.");

        var roles = (await _userManager.GetRolesAsync(appUser)).ToArray();

        return new AuthUserDto(
            appUser.Id,
            profile.UserName,
            appUser.Email ?? string.Empty,
            profile.DisplayName,
            profile.AvatarUrl,
            roles);
    }

    public async Task<AuthUserDto?> GetUserByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var appUser = await _userManager.FindByIdAsync(userId.ToString());
        if (appUser is null)
        {
            return null;
        }

        var profile = await _dbContext.UserProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == userId, cancellationToken);

        if (profile is null)
        {
            return null;
        }

        var roles = (await _userManager.GetRolesAsync(appUser)).ToArray();

        return new AuthUserDto(
            appUser.Id,
            profile.UserName,
            appUser.Email ?? string.Empty,
            profile.DisplayName,
            profile.AvatarUrl,
            roles);
    }

    public async Task UpdateUserNameAsync(
        Guid userId,
        string newUserName,
        CancellationToken cancellationToken = default)
    {
        var normalizedUserName = newUserName.Trim();
        var loweredUserName = normalizedUserName.ToLowerInvariant();

        var existingUser = await _userManager.FindByNameAsync(normalizedUserName);
        if (existingUser is not null && existingUser.Id != userId)
        {
            throw new ConflictException("Bu kullanıcı adı zaten kullanılıyor.", "USERNAME_TAKEN");
        }

        var takenInProfiles = await _dbContext.UserProfiles
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(p => p.Id != userId && p.UserName.ToLower() == loweredUserName, cancellationToken);

        if (takenInProfiles)
        {
            throw new ConflictException("Bu kullanıcı adı zaten kullanılıyor.", "USERNAME_TAKEN");
        }

        var appUser = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException("Kullanıcı bulunamadı.", "USER_NOT_FOUND");

        var updateResult = await _userManager.SetUserNameAsync(appUser, normalizedUserName);
        if (!updateResult.Succeeded)
        {
            ThrowIdentityFailure(updateResult);
        }
    }

    private async Task EnsureDefaultUserRoleExistsAsync()
    {
        if (await _roleManager.RoleExistsAsync(SeedData.UserRoleName))
        {
            return;
        }

        var roleResult = await _roleManager.CreateAsync(new IdentityRole<Guid>(SeedData.UserRoleName));
        if (!roleResult.Succeeded && !await _roleManager.RoleExistsAsync(SeedData.UserRoleName))
        {
            ThrowIdentityFailure(roleResult);
        }
    }

    private static void ThrowIdentityFailure(IdentityResult result)
    {
        var duplicateError = result.Errors.FirstOrDefault(e =>
            string.Equals(e.Code, "DuplicateUserName", StringComparison.Ordinal) ||
            string.Equals(e.Code, "DuplicateEmail", StringComparison.Ordinal));

        if (duplicateError is not null)
        {
            var code = string.Equals(duplicateError.Code, "DuplicateEmail", StringComparison.Ordinal)
                ? "EMAIL_TAKEN"
                : "USERNAME_TAKEN";
            throw new ConflictException(duplicateError.Description, code);
        }

        var failures = result.Errors
            .Select(e => new ValidationFailure(MapIdentityProperty(e.Code), e.Description))
            .ToArray();

        throw new ValidationException(failures);
    }

    private static string MapIdentityProperty(string errorCode)
    {
        if (errorCode.Contains("Password", StringComparison.OrdinalIgnoreCase))
        {
            return "Password";
        }

        if (errorCode.Contains("Email", StringComparison.OrdinalIgnoreCase))
        {
            return "Email";
        }

        if (errorCode.Contains("UserName", StringComparison.OrdinalIgnoreCase))
        {
            return "UserName";
        }

        return "Identity";
    }
}
