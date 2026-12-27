using FluentValidation;
using FluentValidation.Results;
using RechLee.Application.Abstractions.Identity;
using RechLee.Application.Abstractions.Media;
using RechLee.Application.Abstractions.Persistence;
using RechLee.Application.Common;
using RechLee.Application.Common.Exceptions;
using RechLee.Application.DTOs.Posts;
using RechLee.Domain.Entities;
using RechLee.Domain.Enums;

namespace RechLee.Application.Services.Posts;

/// <summary>
/// Gönderi/Reels akışı, oluşturma, arama ve sahiplik doğrulamalı soft delete işlemlerini yürütür.
/// </summary>
public sealed class PostService : IPostService
{
    private const int DefaultLimit = 15;
    private const int MaxLimit = 30;

    private readonly ICurrentUserService _currentUserService;
    private readonly IGenericRepository<Post> _postRepository;
    private readonly IPostReadRepository _postReadRepository;
    private readonly IMediaStorageService _mediaStorageService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<CreatePostRequest> _createValidator;

    public PostService(
        ICurrentUserService currentUserService,
        IGenericRepository<Post> postRepository,
        IPostReadRepository postReadRepository,
        IMediaStorageService mediaStorageService,
        IUnitOfWork unitOfWork,
        IValidator<CreatePostRequest> createValidator)
    {
        _currentUserService = currentUserService;
        _postRepository = postRepository;
        _postReadRepository = postReadRepository;
        _mediaStorageService = mediaStorageService;
        _unitOfWork = unitOfWork;
        _createValidator = createValidator;
    }

    public async Task<CursorPagedResponse<PostDto>> GetFeedAsync(
        FeedType feedType,
        string? query = null,
        MediaType? mediaType = null,
        string? cursor = null,
        int limit = DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(feedType))
        {
            throw new ValidationException(
                [new ValidationFailure(nameof(feedType), "Geçersiz akış türü.")]);
        }

        if (mediaType.HasValue && !Enum.IsDefined(mediaType.Value))
        {
            throw new ValidationException(
                [new ValidationFailure(nameof(mediaType), "Geçersiz medya türü.")]);
        }

        if (feedType == FeedType.Following && (!_currentUserService.IsAuthenticated || _currentUserService.UserId is null))
        {
            throw new UnauthorizedAccessException("Takip edilenler akışı için oturum açmanız gerekiyor.");
        }

        var decodedCursor = CursorCodec.Decode(cursor);
        var clampedLimit = Math.Clamp(limit, 1, MaxLimit);

        return await _postReadRepository.GetFeedAsync(
            feedType,
            _currentUserService.UserId,
            query,
            mediaType,
            decodedCursor?.CreatedAt,
            decodedCursor?.Id,
            clampedLimit,
            cancellationToken);
    }

    public async Task<CursorPagedResponse<PostDto>> GetReelsAsync(
        string? cursor = null,
        int limit = DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        return await GetFeedAsync(
            FeedType.Explore,
            query: null,
            MediaType.ReelsVideo,
            cursor,
            limit,
            cancellationToken);
    }

    public async Task<PostDto> GetByIdAsync(
        Guid postId,
        CancellationToken cancellationToken = default)
    {
        return await _postReadRepository.GetByIdAsync(postId, _currentUserService.UserId, cancellationToken)
            ?? throw new NotFoundException("Gönderi bulunamadı.", "POST_NOT_FOUND");
    }

    public async Task<PostDto> CreatePostAsync(
        CreatePostRequest request,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId
            ?? throw new UnauthorizedAccessException("Oturum açmanız gerekiyor.");

        await ValidationGuard.ValidateAndThrowAsync(_createValidator, request, cancellationToken);

        var storedMedia = await _mediaStorageService.SavePostMediaAsync(request.File, cancellationToken);
        string? thumbnailUrl = null;
        string? uploadedAudioUrl = null;

        try
        {
            if (request.Thumbnail is not null)
            {
                thumbnailUrl = await _mediaStorageService.SaveThumbnailAsync(request.Thumbnail, cancellationToken);
            }

            if (request.AudioFile is not null)
            {
                uploadedAudioUrl = await _mediaStorageService.SaveAudioAsync(request.AudioFile, cancellationToken);
            }

            var resolvedAudioUrl = uploadedAudioUrl
                ?? (string.IsNullOrWhiteSpace(request.AudioUrl) ? null : request.AudioUrl.Trim());

            var post = new Post(
                currentUserId,
                storedMedia.MediaType,
                storedMedia.UrlPath,
                thumbnailUrl,
                request.Caption,
                request.DurationSeconds,
                audioUrl: resolvedAudioUrl);

            await _postRepository.AddAsync(post, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return await _postReadRepository.GetByIdAsync(post.Id, currentUserId, cancellationToken)
                ?? throw new NotFoundException("Oluşturulan gönderi bulunamadı.", "POST_NOT_FOUND");
        }
        catch
        {
            _mediaStorageService.TryDeleteMedia(storedMedia.UrlPath);
            _mediaStorageService.TryDeleteMedia(thumbnailUrl);
            _mediaStorageService.TryDeleteMedia(uploadedAudioUrl);
            throw;
        }
    }

    public async Task DeletePostAsync(
        Guid postId,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId
            ?? throw new UnauthorizedAccessException("Oturum açmanız gerekiyor.");

        var post = await _postRepository.GetByIdForUpdateAsync(postId, cancellationToken)
            ?? throw new NotFoundException("Gönderi bulunamadı.", "POST_NOT_FOUND");

        if (post.AuthorId != currentUserId)
        {
            throw new ForbiddenException("Bu gönderiyi silme yetkiniz yok.", "FORBIDDEN_ACTION");
        }

        post.SoftDelete(DateTimeOffset.UtcNow);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
