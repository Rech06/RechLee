using FluentValidation;
using RechLee.Application.Abstractions.Identity;
using RechLee.Application.Abstractions.Persistence;
using RechLee.Application.Common;
using RechLee.Application.Common.Exceptions;
using RechLee.Application.DTOs.Comments;
using RechLee.Application.DTOs.Posts;
using RechLee.Domain.Entities;

namespace RechLee.Application.Services.Comments;

/// <summary>
/// Gönderi yorumları, 1 seviye yanıt kuralı ve yorum/gönderi sahibi silme yetkisi işlemlerini yürütür.
/// </summary>
public sealed class CommentService : ICommentService
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 30;

    private readonly ICurrentUserService _currentUserService;
    private readonly IGenericRepository<Post> _postRepository;
    private readonly IGenericRepository<Comment> _commentRepository;
    private readonly ICommentReadRepository _commentReadRepository;
    private readonly IDatabaseTransactionManager _transactionManager;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<CreateCommentRequest> _createValidator;

    public CommentService(
        ICurrentUserService currentUserService,
        IGenericRepository<Post> postRepository,
        IGenericRepository<Comment> commentRepository,
        ICommentReadRepository commentReadRepository,
        IDatabaseTransactionManager transactionManager,
        IUnitOfWork unitOfWork,
        IValidator<CreateCommentRequest> createValidator)
    {
        _currentUserService = currentUserService;
        _postRepository = postRepository;
        _commentRepository = commentRepository;
        _commentReadRepository = commentReadRepository;
        _transactionManager = transactionManager;
        _unitOfWork = unitOfWork;
        _createValidator = createValidator;
    }

    public async Task<CursorPagedResponse<CommentDto>> GetByPostIdAsync(
        Guid postId,
        string? cursor = null,
        int limit = DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        var postExists = await _postRepository.ExistsAsync(p => p.Id == postId, cancellationToken);
        if (!postExists)
        {
            throw new NotFoundException("Gönderi bulunamadı.", "POST_NOT_FOUND");
        }

        var decodedCursor = CursorCodec.Decode(cursor);
        var clampedLimit = Math.Clamp(limit, 1, MaxLimit);

        return await _commentReadRepository.GetByPostIdAsync(
            postId,
            decodedCursor?.CreatedAt,
            decodedCursor?.Id,
            clampedLimit,
            cancellationToken);
    }

    public async Task<CommentDto> CreateAsync(
        Guid postId,
        CreateCommentRequest request,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId
            ?? throw new UnauthorizedAccessException("Oturum açmanız gerekiyor.");

        await ValidationGuard.ValidateAndThrowAsync(_createValidator, request, cancellationToken);

        var createdCommentId = await _transactionManager.ExecuteInTransactionAsync(async ct =>
        {
            var post = await _postRepository.GetByIdForUpdateAsync(postId, ct)
                ?? throw new NotFoundException("Gönderi bulunamadı.", "POST_NOT_FOUND");

            Comment? parentComment = null;
            if (request.ParentCommentId.HasValue)
            {
                parentComment = await _commentRepository.GetByIdAsync(request.ParentCommentId.Value, ct)
                    ?? throw new NotFoundException("Yanıtlanacak yorum bulunamadı.", "COMMENT_NOT_FOUND");

                if (parentComment.PostId != postId)
                {
                    throw new BusinessRuleException(
                        "Yanıt yalnızca aynı gönderideki bir yoruma eklenebilir.",
                        "INVALID_PARENT_COMMENT");
                }

                if (parentComment.ParentCommentId.HasValue)
                {
                    throw new BusinessRuleException(
                        "Yorum yanıtları yalnızca 1 seviye derinliğinde olabilir.",
                        "MAX_COMMENT_DEPTH_EXCEEDED");
                }
            }

            var comment = new Comment(postId, currentUserId, request.Content, parentComment);
            await _commentRepository.AddAsync(comment, ct);
            post.IncrementCommentCount();
            await _unitOfWork.SaveChangesAsync(ct);

            return comment.Id;
        }, cancellationToken);

        return await _commentReadRepository.GetByIdAsync(createdCommentId, cancellationToken)
            ?? throw new NotFoundException("Oluşturulan yorum bulunamadı.", "COMMENT_NOT_FOUND");
    }

    public async Task DeleteAsync(
        Guid commentId,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUserService.UserId
            ?? throw new UnauthorizedAccessException("Oturum açmanız gerekiyor.");

        await _transactionManager.ExecuteInTransactionAsync(async ct =>
        {
            var comment = await _commentRepository.GetByIdForUpdateAsync(commentId, ct)
                ?? throw new NotFoundException("Yorum bulunamadı.", "COMMENT_NOT_FOUND");

            var post = await _postRepository.GetByIdForUpdateAsync(comment.PostId, ct)
                ?? throw new NotFoundException("Gönderi bulunamadı.", "POST_NOT_FOUND");

            if (comment.AuthorId != currentUserId && post.AuthorId != currentUserId)
            {
                throw new ForbiddenException("Bu yorumu silme yetkiniz yok.", "FORBIDDEN_ACTION");
            }

            var utcNow = DateTimeOffset.UtcNow;
            if (!comment.IsDeleted)
            {
                comment.SoftDelete(utcNow);
                if (post.CommentCount > 0)
                {
                    post.DecrementCommentCount();
                }

                if (comment.ParentCommentId is null)
                {
                    var activeReplies = await _commentReadRepository.GetActiveRepliesForUpdateAsync(comment.Id, ct);
                    foreach (var reply in activeReplies)
                    {
                        reply.SoftDelete(utcNow);
                        if (post.CommentCount > 0)
                        {
                            post.DecrementCommentCount();
                        }
                    }
                }
            }

            await _unitOfWork.SaveChangesAsync(ct);
        }, cancellationToken);
    }
}
