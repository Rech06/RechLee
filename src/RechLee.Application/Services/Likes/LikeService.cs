using RechLee.Application.Abstractions.Identity;
using RechLee.Application.Abstractions.Persistence;
using RechLee.Application.Common.Exceptions;
using RechLee.Application.DTOs.Likes;
using RechLee.Domain.Entities;

namespace RechLee.Application.Services.Likes;

/// <summary>
/// İdempotent gönderi beğenisi ve atomik LikeCount güncelleme işlemlerini yürütür.
/// </summary>
public sealed class LikeService : ILikeService
{
    private readonly ICurrentUserService _currentUserService;
    private readonly IGenericRepository<Post> _postRepository;
    private readonly ILikeRepository _likeRepository;
    private readonly IDatabaseTransactionManager _transactionManager;
    private readonly IUnitOfWork _unitOfWork;

    public LikeService(
        ICurrentUserService currentUserService,
        IGenericRepository<Post> postRepository,
        ILikeRepository likeRepository,
        IDatabaseTransactionManager transactionManager,
        IUnitOfWork unitOfWork)
    {
        _currentUserService = currentUserService;
        _postRepository = postRepository;
        _likeRepository = likeRepository;
        _transactionManager = transactionManager;
        _unitOfWork = unitOfWork;
    }

    public async Task<LikeStatusDto> LikePostAsync(
        Guid postId,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId
            ?? throw new UnauthorizedAccessException("Oturum açmanız gerekiyor.");

        return await _transactionManager.ExecuteInTransactionAsync(async ct =>
        {
            var post = await _postRepository.GetByIdForUpdateAsync(postId, ct)
                ?? throw new NotFoundException("Gönderi bulunamadı.", "POST_NOT_FOUND");

            var existingLike = await _likeRepository.GetForUpdateAsync(postId, currentUserId, ct);
            if (existingLike is null)
            {
                await _likeRepository.AddAsync(new Like(postId, currentUserId), ct);
                post.IncrementLikeCount();
                await _unitOfWork.SaveChangesAsync(ct);
            }

            return new LikeStatusDto(post.Id, true, post.LikeCount);
        }, cancellationToken);
    }

    public async Task<LikeStatusDto> UnlikePostAsync(
        Guid postId,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId
            ?? throw new UnauthorizedAccessException("Oturum açmanız gerekiyor.");

        return await _transactionManager.ExecuteInTransactionAsync(async ct =>
        {
            var post = await _postRepository.GetByIdForUpdateAsync(postId, ct)
                ?? throw new NotFoundException("Gönderi bulunamadı.", "POST_NOT_FOUND");

            var existingLike = await _likeRepository.GetForUpdateAsync(postId, currentUserId, ct);
            if (existingLike is not null)
            {
                _likeRepository.Remove(existingLike);
                if (post.LikeCount > 0)
                {
                    post.DecrementLikeCount();
                }

                await _unitOfWork.SaveChangesAsync(ct);
            }

            return new LikeStatusDto(post.Id, false, post.LikeCount);
        }, cancellationToken);
    }
}
