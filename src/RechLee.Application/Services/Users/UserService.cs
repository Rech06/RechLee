using FluentValidation;
using FluentValidation.Results;
using RechLee.Application.Abstractions.Identity;
using RechLee.Application.Abstractions.Media;
using RechLee.Application.Abstractions.Persistence;
using RechLee.Application.Common;
using RechLee.Application.Common.Exceptions;
using RechLee.Application.DTOs.Posts;
using RechLee.Application.DTOs.Users;
using RechLee.Domain.Entities;
using RechLee.Domain.Enums;

namespace RechLee.Application.Services.Users;

/// <summary>
/// Kullanıcı profili, arama, avatar güncelleme ve takip/takipten çıkma iş kurallarını yürütür.
/// </summary>
public sealed class UserService : IUserService
{
    private const int DefaultPostsLimit = 15;
    private const int DefaultUsersLimit = 20;
    private const int MaxLimit = 30;

    private readonly ICurrentUserService _currentUserService;
    private readonly IIdentityService _identityService;
    private readonly IGenericRepository<UserProfile> _userProfileRepository;
    private readonly IUserReadRepository _userReadRepository;
    private readonly IPostReadRepository _postReadRepository;
    private readonly IFollowRepository _followRepository;
    private readonly IMediaStorageService _mediaStorageService;
    private readonly IDatabaseTransactionManager _transactionManager;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<UpdateProfileRequest> _updateProfileValidator;
    private readonly IValidator<UpdateAvatarRequest> _updateAvatarValidator;

    public UserService(
        ICurrentUserService currentUserService,
        IIdentityService identityService,
        IGenericRepository<UserProfile> userProfileRepository,
        IUserReadRepository userReadRepository,
        IPostReadRepository postReadRepository,
        IFollowRepository followRepository,
        IMediaStorageService mediaStorageService,
        IDatabaseTransactionManager transactionManager,
        IUnitOfWork unitOfWork,
        IValidator<UpdateProfileRequest> updateProfileValidator,
        IValidator<UpdateAvatarRequest> updateAvatarValidator)
    {
        _currentUserService = currentUserService;
        _identityService = identityService;
        _userProfileRepository = userProfileRepository;
        _userReadRepository = userReadRepository;
        _postReadRepository = postReadRepository;
        _followRepository = followRepository;
        _mediaStorageService = mediaStorageService;
        _transactionManager = transactionManager;
        _unitOfWork = unitOfWork;
        _updateProfileValidator = updateProfileValidator;
        _updateAvatarValidator = updateAvatarValidator;
    }

    public async Task<CursorPagedResponse<UserSummaryDto>> SearchAsync(
        string? query,
        string? cursor = null,
        int limit = DefaultUsersLimit,
        CancellationToken cancellationToken = default)
    {
        var decodedCursor = CursorCodec.Decode(cursor);
        var clampedLimit = Math.Clamp(limit, 1, MaxLimit);

        return await _userReadRepository.SearchAsync(
            query,
            _currentUserService.UserId,
            decodedCursor?.CreatedAt,
            decodedCursor?.Id,
            clampedLimit,
            cancellationToken);
    }

    public async Task<UserProfileDto> GetByUsernameAsync(
        string username,
        CancellationToken cancellationToken = default)
    {
        return await _userReadRepository.GetProfileByUsernameAsync(
                username,
                _currentUserService.UserId,
                cancellationToken)
            ?? throw new NotFoundException("Kullanıcı bulunamadı.", "USER_NOT_FOUND");
    }

    public async Task<CursorPagedResponse<PostDto>> GetUserPostsAsync(
        string username,
        MediaType? mediaType = null,
        string? cursor = null,
        int limit = DefaultPostsLimit,
        CancellationToken cancellationToken = default)
    {
        if (mediaType.HasValue && !Enum.IsDefined(mediaType.Value))
        {
            throw new ValidationException(
                [new ValidationFailure(nameof(mediaType), "Geçersiz medya türü.")]);
        }

        var targetUserId = await _userReadRepository.GetUserIdByUsernameAsync(username, cancellationToken)
            ?? throw new NotFoundException("Kullanıcı bulunamadı.", "USER_NOT_FOUND");

        var decodedCursor = CursorCodec.Decode(cursor);
        var clampedLimit = Math.Clamp(limit, 1, MaxLimit);

        return await _postReadRepository.GetUserPostsAsync(
            targetUserId,
            _currentUserService.UserId,
            mediaType,
            decodedCursor?.CreatedAt,
            decodedCursor?.Id,
            clampedLimit,
            cancellationToken);
    }

    public async Task<CursorPagedResponse<UserSummaryDto>> GetFollowersAsync(
        string username,
        string? cursor = null,
        int limit = DefaultUsersLimit,
        CancellationToken cancellationToken = default)
    {
        var targetUserId = await _userReadRepository.GetUserIdByUsernameAsync(username, cancellationToken)
            ?? throw new NotFoundException("Kullanıcı bulunamadı.", "USER_NOT_FOUND");

        var decodedCursor = CursorCodec.Decode(cursor);
        var clampedLimit = Math.Clamp(limit, 1, MaxLimit);

        return await _userReadRepository.GetFollowersAsync(
            targetUserId,
            _currentUserService.UserId,
            decodedCursor?.CreatedAt,
            decodedCursor?.Id,
            clampedLimit,
            cancellationToken);
    }

    public async Task<CursorPagedResponse<UserSummaryDto>> GetFollowingAsync(
        string username,
        string? cursor = null,
        int limit = DefaultUsersLimit,
        CancellationToken cancellationToken = default)
    {
        var targetUserId = await _userReadRepository.GetUserIdByUsernameAsync(username, cancellationToken)
            ?? throw new NotFoundException("Kullanıcı bulunamadı.", "USER_NOT_FOUND");

        var decodedCursor = CursorCodec.Decode(cursor);
        var clampedLimit = Math.Clamp(limit, 1, MaxLimit);

        return await _userReadRepository.GetFollowingAsync(
            targetUserId,
            _currentUserService.UserId,
            decodedCursor?.CreatedAt,
            decodedCursor?.Id,
            clampedLimit,
            cancellationToken);
    }

    public async Task<UserProfileDto> UpdateProfileAsync(
        UpdateProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId
            ?? throw new UnauthorizedAccessException("Oturum açmanız gerekiyor.");

        await ValidationGuard.ValidateAndThrowAsync(_updateProfileValidator, request, cancellationToken);

        var normalizedUserName = request.UserName.Trim();
        var utcNow = DateTimeOffset.UtcNow;

        await _transactionManager.ExecuteInTransactionAsync(async ct =>
        {
            var profile = await _userProfileRepository.GetByIdForUpdateAsync(currentUserId, ct)
                ?? throw new NotFoundException("Kullanıcı profili bulunamadı.", "USER_NOT_FOUND");

            if (!string.Equals(profile.UserName, normalizedUserName, StringComparison.Ordinal))
            {
                await _identityService.UpdateUserNameAsync(currentUserId, normalizedUserName, ct);
                profile.UpdateUserName(normalizedUserName, utcNow);
            }

            profile.UpdateProfile(request.DisplayName, request.Bio, utcNow);
            await _unitOfWork.SaveChangesAsync(ct);
        }, cancellationToken);

        return await _userReadRepository.GetProfileByIdAsync(currentUserId, currentUserId, cancellationToken)
            ?? throw new NotFoundException("Kullanıcı profili bulunamadı.", "USER_NOT_FOUND");
    }

    public async Task<UserProfileDto> UpdateAvatarAsync(
        UpdateAvatarRequest request,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId
            ?? throw new UnauthorizedAccessException("Oturum açmanız gerekiyor.");

        await ValidationGuard.ValidateAndThrowAsync(_updateAvatarValidator, request, cancellationToken);

        var profile = await _userProfileRepository.GetByIdForUpdateAsync(currentUserId, cancellationToken)
            ?? throw new NotFoundException("Kullanıcı profili bulunamadı.", "USER_NOT_FOUND");

        var newAvatarUrl = await _mediaStorageService.SaveAvatarAsync(request.File, cancellationToken);
        var previousAvatarUrl = profile.AvatarUrl;

        try
        {
            profile.UpdateAvatar(newAvatarUrl, DateTimeOffset.UtcNow);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            _mediaStorageService.TryDeleteMedia(newAvatarUrl);
            throw;
        }

        _mediaStorageService.TryDeleteMedia(previousAvatarUrl);

        return await _userReadRepository.GetProfileByIdAsync(currentUserId, currentUserId, cancellationToken)
            ?? throw new NotFoundException("Kullanıcı profili bulunamadı.", "USER_NOT_FOUND");
    }

    public async Task<FollowStatusDto> FollowAsync(
        Guid targetUserId,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId
            ?? throw new UnauthorizedAccessException("Oturum açmanız gerekiyor.");

        if (targetUserId == currentUserId)
        {
            throw new BusinessRuleException("Kullanıcı kendi kendini takip edemez.", "SELF_FOLLOW_NOT_ALLOWED");
        }

        return await _transactionManager.ExecuteInTransactionAsync(async ct =>
        {
            var currentProfile = await _userProfileRepository.GetByIdForUpdateAsync(currentUserId, ct)
                ?? throw new NotFoundException("Kullanıcı profili bulunamadı.", "USER_NOT_FOUND");

            var targetProfile = await _userProfileRepository.GetByIdForUpdateAsync(targetUserId, ct)
                ?? throw new NotFoundException("Takip edilecek kullanıcı bulunamadı.", "USER_NOT_FOUND");

            var existingFollow = await _followRepository.GetForUpdateAsync(currentUserId, targetUserId, ct);
            if (existingFollow is null)
            {
                await _followRepository.AddAsync(new Follow(currentUserId, targetUserId), ct);
                currentProfile.IncrementFollowingCount();
                targetProfile.IncrementFollowerCount();
                await _unitOfWork.SaveChangesAsync(ct);
            }

            return new FollowStatusDto(targetUserId, true, targetProfile.FollowerCount);
        }, cancellationToken);
    }

    public async Task<FollowStatusDto> UnfollowAsync(
        Guid targetUserId,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId
            ?? throw new UnauthorizedAccessException("Oturum açmanız gerekiyor.");

        if (targetUserId == currentUserId)
        {
            throw new BusinessRuleException("Kullanıcı kendi kendini takipten çıkamaz.", "SELF_FOLLOW_NOT_ALLOWED");
        }

        return await _transactionManager.ExecuteInTransactionAsync(async ct =>
        {
            var currentProfile = await _userProfileRepository.GetByIdForUpdateAsync(currentUserId, ct)
                ?? throw new NotFoundException("Kullanıcı profili bulunamadı.", "USER_NOT_FOUND");

            var targetProfile = await _userProfileRepository.GetByIdForUpdateAsync(targetUserId, ct)
                ?? throw new NotFoundException("Kullanıcı bulunamadı.", "USER_NOT_FOUND");

            var existingFollow = await _followRepository.GetForUpdateAsync(currentUserId, targetUserId, ct);
            if (existingFollow is not null)
            {
                _followRepository.Remove(existingFollow);
                if (currentProfile.FollowingCount > 0)
                {
                    currentProfile.DecrementFollowingCount();
                }

                if (targetProfile.FollowerCount > 0)
                {
                    targetProfile.DecrementFollowerCount();
                }

                await _unitOfWork.SaveChangesAsync(ct);
            }

            return new FollowStatusDto(targetUserId, false, targetProfile.FollowerCount);
        }, cancellationToken);
    }
}
