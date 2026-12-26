using FluentValidation;
using Microsoft.Extensions.Logging;
using RechLee.Application.Abstractions.Identity;
using RechLee.Application.Abstractions.Persistence;
using RechLee.Application.Common;
using RechLee.Application.Common.Exceptions;
using RechLee.Application.DTOs.Auth;
using RechLee.Domain.Entities;

namespace RechLee.Application.Services.Auth;

/// <summary>
/// Kimlik doğrulama ve SHA-256 Refresh Token rotasyon iş mantığını yürütür.
/// </summary>
public sealed class AuthService : IAuthService
{
    private readonly IIdentityService _identityService;
    private readonly ITokenService _tokenService;
    private readonly ICurrentUserService _currentUserService;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IDatabaseTransactionManager _transactionManager;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<RegisterRequest> _registerValidator;
    private readonly IValidator<LoginRequest> _loginValidator;
    private readonly IValidator<RefreshTokenRequest> _refreshValidator;
    private readonly IValidator<LogoutRequest> _logoutValidator;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IIdentityService identityService,
        ITokenService tokenService,
        ICurrentUserService currentUserService,
        IRefreshTokenRepository refreshTokenRepository,
        IDatabaseTransactionManager transactionManager,
        IUnitOfWork unitOfWork,
        IValidator<RegisterRequest> registerValidator,
        IValidator<LoginRequest> loginValidator,
        IValidator<RefreshTokenRequest> refreshValidator,
        IValidator<LogoutRequest> logoutValidator,
        ILogger<AuthService> logger)
    {
        _identityService = identityService;
        _tokenService = tokenService;
        _currentUserService = currentUserService;
        _refreshTokenRepository = refreshTokenRepository;
        _transactionManager = transactionManager;
        _unitOfWork = unitOfWork;
        _registerValidator = registerValidator;
        _loginValidator = loginValidator;
        _refreshValidator = refreshValidator;
        _logoutValidator = logoutValidator;
        _logger = logger;
    }

    public async Task<AuthResponse> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        await ValidationGuard.ValidateAndThrowAsync(_registerValidator, request, cancellationToken);

        var normalizedUserName = request.UserName.Trim();
        var normalizedEmail = request.Email.Trim();
        var normalizedDisplayName = request.DisplayName.Trim();

        return await _transactionManager.ExecuteInTransactionAsync(async ct =>
        {
            var user = await _identityService.RegisterAsync(
                normalizedUserName,
                normalizedEmail,
                normalizedDisplayName,
                request.Password,
                ct);

            return await IssueTokenPairAsync(user, Guid.NewGuid(), ct);
        }, cancellationToken);
    }

    public async Task<AuthResponse> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        await ValidationGuard.ValidateAndThrowAsync(_loginValidator, request, cancellationToken);

        var user = await _identityService.ValidateCredentialsAsync(
            request.EmailOrUserName.Trim(),
            request.Password,
            cancellationToken);

        return await _transactionManager.ExecuteInTransactionAsync(
            ct => IssueTokenPairAsync(user, Guid.NewGuid(), ct),
            cancellationToken);
    }

    public async Task<AuthResponse> RefreshAsync(
        RefreshTokenRequest request,
        CancellationToken cancellationToken = default)
    {
        await ValidationGuard.ValidateAndThrowAsync(_refreshValidator, request, cancellationToken);

        var utcNow = DateTimeOffset.UtcNow;
        var tokenHash = _tokenService.HashToken(request.RefreshToken.Trim());
        var existingToken = await _refreshTokenRepository.GetByTokenHashAsync(tokenHash, cancellationToken);

        if (existingToken is null)
        {
            throw new UnauthorizedAccessException("Geçersiz yenileme anahtarı.");
        }

        if (existingToken.IsRevoked)
        {
            await _refreshTokenRepository.RevokeFamilyAsync(
                existingToken.TokenFamilyId,
                utcNow,
                cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogWarning(
                "Revoked refresh token reuse detected for UserId {UserId}, FamilyId {FamilyId}",
                existingToken.UserId,
                existingToken.TokenFamilyId);

            throw new UnauthorizedAccessException("İptal edilmiş yenileme anahtarı tekrar kullanılamaz.");
        }

        if (existingToken.IsExpired(utcNow))
        {
            throw new UnauthorizedAccessException("Yenileme anahtarının süresi dolmuş.");
        }

        var user = await _identityService.GetUserByIdAsync(existingToken.UserId, cancellationToken)
            ?? throw new UnauthorizedAccessException("Kullanıcı bulunamadı veya hesabı devre dışı.");

        return await _transactionManager.ExecuteInTransactionAsync(async ct =>
        {
            var rawRefreshToken = _tokenService.GenerateRefreshToken();
            var newTokenHash = _tokenService.HashToken(rawRefreshToken);
            var refreshExpiresAt = _tokenService.GetRefreshTokenExpiration(utcNow);

            existingToken.Revoke(utcNow, newTokenHash);

            var rotatedToken = new RefreshToken(
                user.Id,
                newTokenHash,
                existingToken.TokenFamilyId,
                refreshExpiresAt,
                utcNow);

            await _refreshTokenRepository.AddAsync(rotatedToken, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            var accessToken = _tokenService.GenerateAccessToken(
                user.Id,
                user.UserName,
                user.Email,
                user.Roles);

            return new AuthResponse(accessToken.Token, rawRefreshToken, accessToken.ExpiresAt, user);
        }, cancellationToken);
    }

    public async Task LogoutAsync(
        LogoutRequest request,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId
            ?? throw new UnauthorizedAccessException("Oturum açmanız gerekiyor.");

        await ValidationGuard.ValidateAndThrowAsync(_logoutValidator, request, cancellationToken);

        var tokenHash = _tokenService.HashToken(request.RefreshToken.Trim());
        var existingToken = await _refreshTokenRepository.GetByTokenHashAsync(tokenHash, cancellationToken);

        if (existingToken is null)
        {
            return;
        }

        if (existingToken.UserId != currentUserId)
        {
            throw new ForbiddenException("Başka bir kullanıcıya ait oturum anahtarı iptal edilemez.");
        }

        if (existingToken.IsRevoked)
        {
            return;
        }

        existingToken.Revoke(DateTimeOffset.UtcNow);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<AuthUserDto> GetCurrentUserAsync(
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId
            ?? throw new UnauthorizedAccessException("Oturum açmanız gerekiyor.");

        return await _identityService.GetUserByIdAsync(currentUserId, cancellationToken)
            ?? throw new UnauthorizedAccessException("Kullanıcı oturumu geçersiz.");
    }

    private async Task<AuthResponse> IssueTokenPairAsync(
        AuthUserDto user,
        Guid tokenFamilyId,
        CancellationToken cancellationToken)
    {
        var utcNow = DateTimeOffset.UtcNow;
        var rawRefreshToken = _tokenService.GenerateRefreshToken();
        var tokenHash = _tokenService.HashToken(rawRefreshToken);
        var refreshExpiresAt = _tokenService.GetRefreshTokenExpiration(utcNow);

        var refreshToken = new RefreshToken(
            user.Id,
            tokenHash,
            tokenFamilyId,
            refreshExpiresAt,
            utcNow);

        await _refreshTokenRepository.AddAsync(refreshToken, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var accessToken = _tokenService.GenerateAccessToken(
            user.Id,
            user.UserName,
            user.Email,
            user.Roles);

        return new AuthResponse(accessToken.Token, rawRefreshToken, accessToken.ExpiresAt, user);
    }
}
