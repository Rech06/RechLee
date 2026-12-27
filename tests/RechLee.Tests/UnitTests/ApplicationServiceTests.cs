using System.Linq.Expressions;
using FluentValidation;
using Microsoft.Extensions.Logging.Abstractions;
using RechLee.Application.Abstractions.Identity;
using RechLee.Application.Abstractions.Media;
using RechLee.Application.Abstractions.Persistence;
using RechLee.Application.Abstractions.Realtime;
using RechLee.Application.Common;
using RechLee.Application.Common.Exceptions;
using RechLee.Application.DTOs.Auth;
using RechLee.Application.DTOs.Comments;
using RechLee.Application.DTOs.Media;
using RechLee.Application.DTOs.Messages;
using RechLee.Application.DTOs.Posts;
using RechLee.Application.DTOs.Users;
using RechLee.Application.Services.Auth;
using RechLee.Application.Services.Comments;
using RechLee.Application.Services.Messages;
using RechLee.Application.Services.Posts;
using RechLee.Application.Services.Users;
using RechLee.Application.Validators;
using RechLee.Domain.Common;
using RechLee.Domain.Entities;
using RechLee.Domain.Enums;

namespace RechLee.Tests.UnitTests;

/// <summary>
/// AuthService, PostService, CommentService ve UserService iş kurallarını birim testleriyle doğrular.
/// </summary>
public sealed class ApplicationServiceTests
{
    [Fact]
    public async Task AuthService_RefreshAsync_WhenValid_ShouldRotateTokenAndKeepSameFamily()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var tokenRepo = new InMemoryRefreshTokenRepo();
        var tokenService = new StubTokenService();
        var unitOfWork = new FakeUnitOfWork();
        var identityService = new StubIdentityService(
            new AuthUserDto(userId, "alice", "alice@rechlee.local", "Alice", null, ["User"]));

        var rawOld = "old-refresh-token";
        var oldEntity = new RefreshToken(
            userId,
            tokenService.HashToken(rawOld),
            familyId,
            DateTimeOffset.UtcNow.AddDays(7));
        await tokenRepo.AddAsync(oldEntity);

        var authService = CreateAuthService(identityService, tokenService, new StubCurrentUser(userId), tokenRepo, unitOfWork);

        // Act
        var response = await authService.RefreshAsync(new RefreshTokenRequest(rawOld));

        // Assert
        Assert.NotEqual(rawOld, response.RefreshToken);
        Assert.True(oldEntity.IsRevoked);
        Assert.Equal(tokenService.HashToken(response.RefreshToken), oldEntity.ReplacedByTokenHash);
        Assert.Equal(2, tokenRepo.Tokens.Count);
        Assert.All(tokenRepo.Tokens, t => Assert.Equal(familyId, t.TokenFamilyId));
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task AuthService_RefreshAsync_WhenRevokedTokenReused_ShouldRevokeEntireFamilyAndThrow401()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var tokenRepo = new InMemoryRefreshTokenRepo();
        var tokenService = new StubTokenService();
        var unitOfWork = new FakeUnitOfWork();
        var identityService = new StubIdentityService(
            new AuthUserDto(userId, "alice", "alice@rechlee.local", "Alice", null, ["User"]));

        var rawOld = "reused-token";
        var oldEntity = new RefreshToken(userId, tokenService.HashToken(rawOld), familyId, DateTimeOffset.UtcNow.AddDays(7));
        oldEntity.Revoke(DateTimeOffset.UtcNow.AddMinutes(-1), "HASH_NEW");
        var activeChild = new RefreshToken(userId, "HASH_NEW", familyId, DateTimeOffset.UtcNow.AddDays(7));
        await tokenRepo.AddAsync(oldEntity);
        await tokenRepo.AddAsync(activeChild);

        var authService = CreateAuthService(identityService, tokenService, new StubCurrentUser(null), tokenRepo, unitOfWork);

        // Act & Assert
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            authService.RefreshAsync(new RefreshTokenRequest(rawOld)));

        Assert.True(activeChild.IsRevoked);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task PostService_GetFeedFollowing_WhenAnonymous_ShouldThrowUnauthorizedAccessException()
    {
        // Arrange
        var postService = new PostService(
            new StubCurrentUser(null),
            new InMemoryGenericRepo<Post>(),
            new StubPostReadRepo(),
            new StubMediaStorage(),
            new FakeUnitOfWork(),
            new CreatePostRequestValidator());

        // Act & Assert
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            postService.GetFeedAsync(FeedType.Following));
    }

    [Fact]
    public async Task PostService_DeletePostAsync_WhenNotAuthor_ShouldThrowForbiddenException()
    {
        // Arrange
        var authorId = Guid.NewGuid();
        var intruderId = Guid.NewGuid();
        var post = new Post(authorId, MediaType.Photo, "/api/v1/media/photos/abc.jpg");
        var postRepo = new InMemoryGenericRepo<Post>(post);
        var postService = new PostService(
            new StubCurrentUser(intruderId),
            postRepo,
            new StubPostReadRepo(),
            new StubMediaStorage(),
            new FakeUnitOfWork(),
            new CreatePostRequestValidator());

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => postService.DeletePostAsync(post.Id));
        Assert.False(post.IsDeleted);
    }

    [Fact]
    public async Task CommentService_CreateAndDelete_ShouldEnforceDepthAndOwnerOrPostOwnerRule()
    {
        // Arrange
        var postOwnerId = Guid.NewGuid();
        var commenterId = Guid.NewGuid();
        var thirdPartyId = Guid.NewGuid();

        var post = new Post(postOwnerId, MediaType.Photo, "/api/v1/media/photos/p1.jpg");
        var rootComment = new Comment(post.Id, commenterId, "Kök yorum");
        var replyComment = new Comment(post.Id, postOwnerId, "1. seviye yanıt", parentComment: rootComment);
        post.IncrementCommentCount();
        post.IncrementCommentCount();

        var postRepo = new InMemoryGenericRepo<Post>(post);
        var commentRepo = new InMemoryGenericRepo<Comment>(rootComment, replyComment);
        var commentReadRepo = new StubCommentReadRepo(commentRepo);
        var unitOfWork = new FakeUnitOfWork();

        var thirdPartyService = new CommentService(
            new StubCurrentUser(thirdPartyId),
            postRepo,
            commentRepo,
            commentReadRepo,
            new PassthroughTransactionManager(),
            unitOfWork,
            new CreateCommentRequestValidator());

        // Act & Assert: 2nd-level reply throws BusinessRuleException
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            thirdPartyService.CreateAsync(post.Id, new CreateCommentRequest("İkinci seviye", replyComment.Id)));

        // Act & Assert: 3rd-party delete throws ForbiddenException
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            thirdPartyService.DeleteAsync(rootComment.Id));

        // Act: Post owner deletes root comment -> soft deletes root + active reply and decrements CommentCount
        var postOwnerService = new CommentService(
            new StubCurrentUser(postOwnerId),
            postRepo,
            commentRepo,
            commentReadRepo,
            new PassthroughTransactionManager(),
            unitOfWork,
            new CreateCommentRequestValidator());

        await postOwnerService.DeleteAsync(rootComment.Id);

        Assert.True(rootComment.IsDeleted);
        Assert.True(replyComment.IsDeleted);
        Assert.Equal(0, post.CommentCount);
    }

    [Fact]
    public async Task UserService_FollowAsync_WhenSelfFollow_ShouldThrowBusinessRuleException()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var userService = new UserService(
            new StubCurrentUser(userId),
            new StubIdentityService(new AuthUserDto(userId, "alice", "alice@rechlee.local", "Alice", null, ["User"])),
            new InMemoryGenericRepo<UserProfile>(new UserProfile(userId, "alice", "Alice")),
            new StubUserReadRepo(),
            new StubPostReadRepo(),
            new InMemoryFollowRepo(),
            new StubMediaStorage(),
            new PassthroughTransactionManager(),
            new FakeUnitOfWork(),
            new UpdateProfileRequestValidator(),
            new UpdateAvatarRequestValidator());

        // Act & Assert
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => userService.FollowAsync(userId));
        Assert.Equal("SELF_FOLLOW_NOT_ALLOWED", ex.ErrorCode);
    }

    [Fact]
    public async Task PostService_CreatePostAsync_WhenAudioFileUploadedAndSaveFails_ShouldCleanUpUploadedAudio()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var storage = new RecordingMediaStorage();
        var postService = new PostService(
            new StubCurrentUser(userId),
            new InMemoryGenericRepo<Post>(),
            new StubPostReadRepo(),
            storage,
            new ThrowingUnitOfWork(),
            new CreatePostRequestValidator());

        using var photoStream = new MemoryStream([0xFF, 0xD8, 0xFF, 0xE0]);
        using var audioStream = new MemoryStream([(byte)'I', (byte)'D', (byte)'3', 0x03]);
        var request = new CreatePostRequest(
            new MediaUploadInput(photoStream, "photo.jpg", "image/jpeg", photoStream.Length),
            Thumbnail: null,
            Caption: "Sesli gönderi",
            DurationSeconds: null,
            AudioFile: new MediaUploadInput(audioStream, "song.mp3", "audio/mpeg", audioStream.Length));

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => postService.CreatePostAsync(request));
        Assert.Contains("/api/v1/media/photos/a.jpg", storage.DeletedPaths);
        Assert.Contains("/api/v1/media/audios/a.mp3", storage.DeletedPaths);
    }

    [Fact]
    public async Task MessageService_ShouldEnforceSelfDmForbiddenAndIdempotentRead()
    {
        // Arrange
        var aliceId = Guid.NewGuid();
        var bobId = Guid.NewGuid();
        var charlieId = Guid.NewGuid();
        var alice = new UserProfile(aliceId, "alice", "Alice");
        var bob = new UserProfile(bobId, "bob", "Bob");

        var userRepo = new InMemoryGenericRepo<UserProfile>(alice, bob);
        var conversationRepo = new InMemoryGenericRepo<Conversation>();
        var messageRepo = new InMemoryGenericRepo<Message>();
        var messageReadRepo = new InMemoryMessageReadRepo(conversationRepo, messageRepo);
        var unitOfWork = new FakeUnitOfWork();
        var realtimeNotifier = new RecordingRealtimeNotifier();

        var aliceService = new MessageService(
            new StubCurrentUser(aliceId),
            userRepo,
            conversationRepo,
            messageRepo,
            messageReadRepo,
            new PassthroughTransactionManager(),
            unitOfWork,
            new SendMessageRequestValidator(),
            realtimeNotifier);

        // Self-DM -> BusinessRuleException (422)
        var selfEx = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            aliceService.SendMessageAsync(new SendMessageRequest(aliceId, "Kendime")));
        Assert.Equal("SELF_MESSAGE_NOT_ALLOWED", selfEx.ErrorCode);
        Assert.Empty(realtimeNotifier.SentMessages);

        // Alice -> Bob message
        var sent = await aliceService.SendMessageAsync(new SendMessageRequest(bobId, "  Merhaba Bob!  "));
        Assert.Equal("Merhaba Bob!", sent.Content);
        Assert.False(sent.IsRead);
        Assert.Single(realtimeNotifier.SentMessages);
        Assert.Equal(sent.Id, realtimeNotifier.SentMessages[0].Id);

        // 3rd-party Charlie cannot read or mark read -> ForbiddenException (403)
        var charlieService = new MessageService(
            new StubCurrentUser(charlieId),
            userRepo,
            conversationRepo,
            messageRepo,
            messageReadRepo,
            new PassthroughTransactionManager(),
            unitOfWork,
            new SendMessageRequestValidator(),
            realtimeNotifier);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            charlieService.GetConversationMessagesAsync(sent.ConversationId));
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            charlieService.MarkConversationAsReadAsync(sent.ConversationId));

        // Bob marks as read -> MarkedCount == 1, second call -> 0
        var bobService = new MessageService(
            new StubCurrentUser(bobId),
            userRepo,
            conversationRepo,
            messageRepo,
            messageReadRepo,
            new PassthroughTransactionManager(),
            unitOfWork,
            new SendMessageRequestValidator(),
            realtimeNotifier);

        var firstRead = await bobService.MarkConversationAsReadAsync(sent.ConversationId);
        var secondRead = await bobService.MarkConversationAsReadAsync(sent.ConversationId);
        Assert.Equal(1, firstRead.MarkedCount);
        Assert.Equal(0, secondRead.MarkedCount);
        var readEvent = Assert.Single(realtimeNotifier.ReadNotifications);
        Assert.Equal(sent.ConversationId, readEvent.ConversationId);
        Assert.Equal(bobId, readEvent.ReaderUserId);
        Assert.Equal(aliceId, readEvent.OtherParticipantUserId);
    }

    private static AuthService CreateAuthService(
        IIdentityService identityService,
        ITokenService tokenService,
        ICurrentUserService currentUserService,
        IRefreshTokenRepository refreshTokenRepository,
        IUnitOfWork unitOfWork)
    {
        return new AuthService(
            identityService,
            tokenService,
            currentUserService,
            refreshTokenRepository,
            new PassthroughTransactionManager(),
            unitOfWork,
            new RegisterRequestValidator(),
            new LoginRequestValidator(),
            new RefreshTokenRequestValidator(),
            new LogoutRequestValidator(),
            NullLogger<AuthService>.Instance);
    }

    private sealed class StubCurrentUser(Guid? userId, string role = "User") : ICurrentUserService
    {
        public Guid? UserId => userId;
        public string? UserName => userId.HasValue ? "user" : null;
        public bool IsAuthenticated => userId.HasValue;
        public bool IsInRole(string r) => IsAuthenticated && string.Equals(r, role, StringComparison.Ordinal);
    }

    private sealed class StubTokenService : ITokenService
    {
        private int _counter;

        public AccessTokenResult GenerateAccessToken(Guid userId, string userName, string email, IReadOnlyList<string> roles)
            => new($"access-{userId}", DateTimeOffset.UtcNow.AddMinutes(15));

        public string GenerateRefreshToken() => $"refresh-{++_counter}-{Guid.NewGuid():N}";

        public string HashToken(string rawToken) => $"HASH::{rawToken}";

        public DateTimeOffset GetRefreshTokenExpiration(DateTimeOffset utcNow) => utcNow.AddDays(7);
    }

    private sealed class StubIdentityService(AuthUserDto user) : IIdentityService
    {
        public Task<AuthUserDto> RegisterAsync(string userName, string email, string displayName, string password, CancellationToken cancellationToken = default)
            => Task.FromResult(user);

        public Task<AuthUserDto> ValidateCredentialsAsync(string emailOrUserName, string password, CancellationToken cancellationToken = default)
            => Task.FromResult(user);

        public Task<AuthUserDto?> GetUserByIdAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult<AuthUserDto?>(userId == user.Id ? user : null);

        public Task UpdateUserNameAsync(Guid userId, string newUserName, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class InMemoryRefreshTokenRepo : IRefreshTokenRepository
    {
        public List<RefreshToken> Tokens { get; } = [];

        public Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default)
            => Task.FromResult(Tokens.FirstOrDefault(t => t.TokenHash == tokenHash));

        public Task AddAsync(RefreshToken refreshToken, CancellationToken cancellationToken = default)
        {
            Tokens.Add(refreshToken);
            return Task.CompletedTask;
        }

        public Task RevokeFamilyAsync(Guid tokenFamilyId, DateTimeOffset utcNow, CancellationToken cancellationToken = default)
        {
            foreach (var token in Tokens.Where(t => t.TokenFamilyId == tokenFamilyId && !t.IsRevoked))
            {
                token.Revoke(utcNow);
            }

            return Task.CompletedTask;
        }
    }

    private sealed class InMemoryGenericRepo<T>(params T[] initial) : IGenericRepository<T> where T : BaseEntity
    {
        public List<T> Items { get; } = [.. initial];

        public Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(Items.FirstOrDefault(x => x.Id == id && (x is not ISoftDeletable s || !s.IsDeleted)));

        public Task<T?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default)
            => GetByIdAsync(id, cancellationToken);

        public Task<bool> ExistsAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult(Items.AsQueryable().Any(predicate));

        public Task<PagedResult<T>> GetPagedAsync(int pageNumber, int pageSize, Expression<Func<T, bool>>? predicate = null, CancellationToken cancellationToken = default)
            => Task.FromResult(new PagedResult<T>([], 0, pageNumber, pageSize));

        public Task AddAsync(T entity, CancellationToken cancellationToken = default)
        {
            Items.Add(entity);
            return Task.CompletedTask;
        }

        public void Update(T entity) { }

        public void Remove(T entity) => Items.Remove(entity);
    }

    private sealed class StubCommentReadRepo(InMemoryGenericRepo<Comment> repo) : ICommentReadRepository
    {
        public Task<CursorPagedResponse<CommentDto>> GetByPostIdAsync(Guid postId, DateTimeOffset? cursorCreatedAt, Guid? cursorId, int limit, CancellationToken cancellationToken = default)
            => Task.FromResult(new CursorPagedResponse<CommentDto>([], null, false));

        public Task<CommentDto?> GetByIdAsync(Guid commentId, CancellationToken cancellationToken = default)
            => Task.FromResult<CommentDto?>(null);

        public Task<IReadOnlyList<Comment>> GetActiveRepliesForUpdateAsync(Guid parentCommentId, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<Comment> result = repo.Items
                .Where(c => c.ParentCommentId == parentCommentId && !c.IsDeleted)
                .ToArray();
            return Task.FromResult(result);
        }
    }

    private sealed class StubPostReadRepo : IPostReadRepository
    {
        public Task<CursorPagedResponse<PostDto>> GetFeedAsync(FeedType feedType, Guid? currentUserId, string? query, MediaType? mediaType, DateTimeOffset? cursorCreatedAt, Guid? cursorId, int limit, CancellationToken cancellationToken = default)
            => Task.FromResult(new CursorPagedResponse<PostDto>([], null, false));

        public Task<CursorPagedResponse<PostDto>> GetUserPostsAsync(Guid targetUserId, Guid? currentUserId, MediaType? mediaType, DateTimeOffset? cursorCreatedAt, Guid? cursorId, int limit, CancellationToken cancellationToken = default)
            => Task.FromResult(new CursorPagedResponse<PostDto>([], null, false));

        public Task<PostDto?> GetByIdAsync(Guid postId, Guid? currentUserId, CancellationToken cancellationToken = default)
            => Task.FromResult<PostDto?>(null);
    }

    private sealed class StubUserReadRepo : IUserReadRepository
    {
        public Task<CursorPagedResponse<UserSummaryDto>> SearchAsync(string? query, Guid? currentUserId, DateTimeOffset? cursorCreatedAt, Guid? cursorId, int limit, CancellationToken cancellationToken = default)
            => Task.FromResult(new CursorPagedResponse<UserSummaryDto>([], null, false));

        public Task<UserProfileDto?> GetProfileByUsernameAsync(string userName, Guid? currentUserId, CancellationToken cancellationToken = default)
            => Task.FromResult<UserProfileDto?>(null);

        public Task<UserProfileDto?> GetProfileByIdAsync(Guid userId, Guid? currentUserId, CancellationToken cancellationToken = default)
            => Task.FromResult<UserProfileDto?>(null);

        public Task<Guid?> GetUserIdByUsernameAsync(string userName, CancellationToken cancellationToken = default)
            => Task.FromResult<Guid?>(null);

        public Task<CursorPagedResponse<UserSummaryDto>> GetFollowersAsync(Guid targetUserId, Guid? currentUserId, DateTimeOffset? cursorCreatedAt, Guid? cursorId, int limit, CancellationToken cancellationToken = default)
            => Task.FromResult(new CursorPagedResponse<UserSummaryDto>([], null, false));

        public Task<CursorPagedResponse<UserSummaryDto>> GetFollowingAsync(Guid targetUserId, Guid? currentUserId, DateTimeOffset? cursorCreatedAt, Guid? cursorId, int limit, CancellationToken cancellationToken = default)
            => Task.FromResult(new CursorPagedResponse<UserSummaryDto>([], null, false));
    }

    private sealed class InMemoryFollowRepo : IFollowRepository
    {
        private readonly List<Follow> _follows = [];

        public Task<Follow?> GetForUpdateAsync(Guid followerId, Guid followingId, CancellationToken cancellationToken = default)
            => Task.FromResult(_follows.FirstOrDefault(f => f.FollowerId == followerId && f.FollowingId == followingId));

        public Task AddAsync(Follow follow, CancellationToken cancellationToken = default)
        {
            _follows.Add(follow);
            return Task.CompletedTask;
        }

        public void Remove(Follow follow) => _follows.Remove(follow);
    }

    private sealed class StubMediaStorage : IMediaStorageService
    {
        public Task<StoredMediaResult> SavePostMediaAsync(MediaUploadInput file, CancellationToken cancellationToken = default)
            => Task.FromResult(new StoredMediaResult("/api/v1/media/photos/a.jpg", MediaType.Photo));

        public Task<string> SaveThumbnailAsync(MediaUploadInput file, CancellationToken cancellationToken = default)
            => Task.FromResult("/api/v1/media/thumbnails/t.jpg");

        public Task<string> SaveAvatarAsync(MediaUploadInput file, CancellationToken cancellationToken = default)
            => Task.FromResult("/api/v1/media/avatars/a.jpg");

        public Task<string> SaveAudioAsync(MediaUploadInput file, CancellationToken cancellationToken = default)
            => Task.FromResult("/api/v1/media/audios/a.mp3");

        public MediaFileDescriptor? GetMediaFile(string bucket, string fileName) => null;

        public void TryDeleteMedia(string? urlPath) { }
    }

    private sealed class PassthroughTransactionManager : IDatabaseTransactionManager
    {
        public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken = default)
            => operation(cancellationToken);

        public Task<TResult> ExecuteInTransactionAsync<TResult>(Func<CancellationToken, Task<TResult>> operation, CancellationToken cancellationToken = default)
            => operation(cancellationToken);
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }
    }

    private sealed class ThrowingUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Simulated DB failure");
    }

    private sealed class RecordingMediaStorage : IMediaStorageService
    {
        public List<string> DeletedPaths { get; } = [];

        public Task<StoredMediaResult> SavePostMediaAsync(MediaUploadInput file, CancellationToken cancellationToken = default)
            => Task.FromResult(new StoredMediaResult("/api/v1/media/photos/a.jpg", MediaType.Photo));

        public Task<string> SaveThumbnailAsync(MediaUploadInput file, CancellationToken cancellationToken = default)
            => Task.FromResult("/api/v1/media/thumbnails/t.jpg");

        public Task<string> SaveAvatarAsync(MediaUploadInput file, CancellationToken cancellationToken = default)
            => Task.FromResult("/api/v1/media/avatars/a.jpg");

        public Task<string> SaveAudioAsync(MediaUploadInput file, CancellationToken cancellationToken = default)
            => Task.FromResult("/api/v1/media/audios/a.mp3");

        public MediaFileDescriptor? GetMediaFile(string bucket, string fileName) => null;

        public void TryDeleteMedia(string? urlPath)
        {
            if (!string.IsNullOrWhiteSpace(urlPath))
            {
                DeletedPaths.Add(urlPath);
            }
        }
    }

    private sealed class InMemoryMessageReadRepo(
        InMemoryGenericRepo<Conversation> conversationRepo,
        InMemoryGenericRepo<Message> messageRepo) : IMessageReadRepository
    {
        public Task<CursorPagedResponse<ConversationDto>> GetConversationsAsync(
            Guid currentUserId,
            DateTimeOffset? cursorTimestamp,
            Guid? cursorId,
            int limit,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new CursorPagedResponse<ConversationDto>([], null, false));

        public Task<Guid?> GetConversationIdByParticipantsAsync(
            Guid participantOneId,
            Guid participantTwoId,
            CancellationToken cancellationToken = default)
        {
            var match = conversationRepo.Items.FirstOrDefault(
                c => c.ParticipantOneId == participantOneId && c.ParticipantTwoId == participantTwoId);
            return Task.FromResult(match?.Id);
        }

        public Task<Conversation?> GetConversationByParticipantsForUpdateAsync(
            Guid participantOneId,
            Guid participantTwoId,
            CancellationToken cancellationToken = default)
        {
            var match = conversationRepo.Items.FirstOrDefault(
                c => c.ParticipantOneId == participantOneId && c.ParticipantTwoId == participantTwoId);
            return Task.FromResult(match);
        }

        public Task<CursorPagedResponse<MessageDto>> GetConversationMessagesAsync(
            Guid conversationId,
            DateTimeOffset? cursorCreatedAt,
            Guid? cursorId,
            int limit,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new CursorPagedResponse<MessageDto>([], null, false));

        public Task<IReadOnlyList<Message>> GetUnreadMessagesForUpdateAsync(
            Guid conversationId,
            Guid recipientId,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<Message> result = messageRepo.Items
                .Where(m => m.ConversationId == conversationId && m.RecipientId == recipientId && !m.IsRead && !m.IsDeleted)
                .ToArray();
            return Task.FromResult(result);
        }

        public Task<int> GetUnreadCountAsync(Guid currentUserId, CancellationToken cancellationToken = default)
            => Task.FromResult(messageRepo.Items.Count(m => m.RecipientId == currentUserId && !m.IsRead && !m.IsDeleted));
    }

    private sealed class RecordingRealtimeNotifier : IRealtimeNotifier
    {
        public List<MessageDto> SentMessages { get; } = [];
        public List<(Guid ConversationId, Guid ReaderUserId, Guid OtherParticipantUserId, DateTimeOffset ReadAt)> ReadNotifications { get; } = [];

        public Task NotifyMessageReceivedAsync(MessageDto message, CancellationToken cancellationToken = default)
        {
            SentMessages.Add(message);
            return Task.CompletedTask;
        }

        public Task NotifyMessagesReadAsync(
            Guid conversationId,
            Guid readerUserId,
            Guid otherParticipantUserId,
            DateTimeOffset readAt,
            CancellationToken cancellationToken = default)
        {
            ReadNotifications.Add((conversationId, readerUserId, otherParticipantUserId, readAt));
            return Task.CompletedTask;
        }
    }
}
