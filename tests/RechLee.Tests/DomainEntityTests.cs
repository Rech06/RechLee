using RechLee.Domain.Common;
using RechLee.Domain.Entities;
using RechLee.Domain.Enums;

namespace RechLee.Tests;

/// <summary>
/// Domain varlıklarının iş kurallarını ve değişmezlerini (invariants) doğrular.
/// </summary>
public sealed class DomainEntityTests
{
    [Fact]
    public void Post_WhenReelsVideoHasValidThumbnailAndDuration_ShouldCreateSuccessfully()
    {
        // Arrange
        var authorId = Guid.NewGuid();
        var createdAt = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(3));

        // Act
        var post = new Post(
            authorId,
            MediaType.ReelsVideo,
            " /media/videos/reel.mp4 ",
            " /media/thumbs/reel.jpg ",
            " İlk Reels videosu ",
            durationSeconds: 45,
            createdAt: createdAt);

        // Assert
        Assert.NotEqual(Guid.Empty, post.Id);
        Assert.Equal(authorId, post.AuthorId);
        Assert.Equal(MediaType.ReelsVideo, post.MediaType);
        Assert.Equal("/media/videos/reel.mp4", post.MediaUrl);
        Assert.Equal("/media/thumbs/reel.jpg", post.ThumbnailUrl);
        Assert.Equal("İlk Reels videosu", post.Caption);
        Assert.Equal(45, post.DurationSeconds);
        Assert.Equal(0, post.LikeCount);
        Assert.Equal(0, post.CommentCount);
        Assert.False(post.IsDeleted);
        Assert.Null(post.DeletedAt);
        Assert.Equal(createdAt.ToUniversalTime(), post.CreatedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Post_WhenReelsVideoHasMissingThumbnail_ShouldThrowDomainException(string? thumbnailUrl)
    {
        // Arrange
        var authorId = Guid.NewGuid();

        // Act
        var action = () => new Post(
            authorId,
            MediaType.ReelsVideo,
            "/media/videos/reel.mp4",
            thumbnailUrl,
            durationSeconds: 30);

        // Assert
        Assert.Throws<DomainException>(action);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-10)]
    [InlineData(Post.MaxReelsDurationSeconds + 1)]
    public void Post_WhenReelsVideoDurationIsOutOfRange_ShouldThrowDomainException(int? durationSeconds)
    {
        // Arrange
        var authorId = Guid.NewGuid();

        // Act
        var action = () => new Post(
            authorId,
            MediaType.ReelsVideo,
            "/media/videos/reel.mp4",
            "/media/thumbs/reel.jpg",
            durationSeconds: durationSeconds);

        // Assert
        Assert.Throws<DomainException>(action);
    }

    [Fact]
    public void Post_WhenPhotoHasNullDuration_ShouldCreateSuccessfully()
    {
        // Arrange
        var authorId = Guid.NewGuid();

        // Act
        var post = new Post(
            authorId,
            MediaType.Photo,
            "/media/photos/photo.jpg",
            caption: "   ");

        // Assert
        Assert.Equal(MediaType.Photo, post.MediaType);
        Assert.Null(post.DurationSeconds);
        Assert.Null(post.ThumbnailUrl);
        Assert.Null(post.Caption);
    }

    [Fact]
    public void Post_WhenPhotoHasDuration_ShouldThrowDomainException()
    {
        // Arrange
        var authorId = Guid.NewGuid();

        // Act
        var action = () => new Post(
            authorId,
            MediaType.Photo,
            "/media/photos/photo.jpg",
            durationSeconds: 10);

        // Assert
        Assert.Throws<DomainException>(action);
    }

    [Fact]
    public void Post_WhenCaptionExceedsMaxLength_ShouldThrowDomainException()
    {
        // Arrange
        var authorId = Guid.NewGuid();
        var oversizedCaption = new string('a', Post.CaptionMaxLength + 1);

        // Act
        var action = () => new Post(
            authorId,
            MediaType.Photo,
            "/media/photos/photo.jpg",
            caption: oversizedCaption);

        // Assert
        Assert.Throws<DomainException>(action);
    }

    [Fact]
    public void Post_CountersAndUpdateCaption_ShouldEnforceNonNegativeAndLengthRules()
    {
        // Arrange
        var post = new Post(Guid.NewGuid(), MediaType.Photo, "/media/photos/photo.jpg");
        var updateTime = DateTimeOffset.UtcNow;

        // Act
        post.IncrementLikeCount();
        post.DecrementLikeCount();
        post.IncrementCommentCount();
        post.DecrementCommentCount();
        post.UpdateCaption("Güncel açıklama", updateTime);

        // Assert
        Assert.Equal(0, post.LikeCount);
        Assert.Equal(0, post.CommentCount);
        Assert.Equal("Güncel açıklama", post.Caption);
        Assert.Equal(updateTime, post.UpdatedAt);
        Assert.Throws<DomainException>(() => post.DecrementLikeCount());
        Assert.Throws<DomainException>(() => post.DecrementCommentCount());
        Assert.Throws<DomainException>(() => post.UpdateCaption(new string('x', Post.CaptionMaxLength + 1)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Comment_WhenContentIsEmptyOrWhitespace_ShouldThrowDomainException(string content)
    {
        // Arrange
        var postId = Guid.NewGuid();
        var authorId = Guid.NewGuid();

        // Act
        var action = () => new Comment(postId, authorId, content);

        // Assert
        Assert.Throws<DomainException>(action);
    }

    [Fact]
    public void Comment_WhenContentExceedsMaxLength_ShouldThrowDomainException()
    {
        // Arrange
        var content = new string('c', Comment.ContentMaxLength + 1);

        // Act
        var action = () => new Comment(Guid.NewGuid(), Guid.NewGuid(), content);

        // Assert
        Assert.Throws<DomainException>(action);
    }

    [Fact]
    public void Comment_WhenReplyingToRootCommentOnSamePost_ShouldSetOnlyParentCommentId()
    {
        // Arrange
        var postId = Guid.NewGuid();
        var rootComment = new Comment(postId, Guid.NewGuid(), "Kök yorum");

        // Act
        var reply = new Comment(postId, Guid.NewGuid(), "Yanıt yorumu", parentComment: rootComment);

        // Assert
        Assert.Equal(rootComment.Id, reply.ParentCommentId);
        Assert.Null(reply.ParentComment);
    }

    [Fact]
    public void Comment_WhenReplyingToCommentFromDifferentPost_ShouldThrowDomainException()
    {
        // Arrange
        var rootComment = new Comment(Guid.NewGuid(), Guid.NewGuid(), "Kök yorum");
        var otherPostId = Guid.NewGuid();

        // Act
        var action = () => new Comment(otherPostId, Guid.NewGuid(), "Yanıt", parentComment: rootComment);

        // Assert
        Assert.Throws<DomainException>(action);
    }

    [Fact]
    public void Comment_WhenReplyingToReply_ShouldThrowDomainExceptionForOneLevelDepthLimit()
    {
        // Arrange
        var postId = Guid.NewGuid();
        var rootComment = new Comment(postId, Guid.NewGuid(), "Kök yorum");
        var firstReply = new Comment(postId, Guid.NewGuid(), "Birinci seviye yanıt", parentComment: rootComment);

        // Act
        var action = () => new Comment(postId, Guid.NewGuid(), "İkinci seviye yanıt", parentComment: firstReply);

        // Assert
        Assert.Throws<DomainException>(action);
    }

    [Fact]
    public void Comment_WhenReplyingToDeletedComment_ShouldThrowDomainException()
    {
        // Arrange
        var postId = Guid.NewGuid();
        var deletedRootComment = new Comment(postId, Guid.NewGuid(), "Silinecek yorum");
        deletedRootComment.SoftDelete(DateTimeOffset.UtcNow);

        // Act
        var action = () => new Comment(postId, Guid.NewGuid(), "Yanıt", parentComment: deletedRootComment);

        // Assert
        Assert.Throws<DomainException>(action);
    }

    [Fact]
    public void Follow_WhenFollowerEqualsFollowing_ShouldThrowDomainException()
    {
        // Arrange
        var userId = Guid.NewGuid();

        // Act
        var action = () => new Follow(userId, userId);

        // Assert
        Assert.Throws<DomainException>(action);
    }

    [Fact]
    public void Follow_WhenIdsAreEmpty_ShouldThrowDomainException()
    {
        // Arrange
        var validId = Guid.NewGuid();

        // Act & Assert
        Assert.Throws<DomainException>(() => new Follow(Guid.Empty, validId));
        Assert.Throws<DomainException>(() => new Follow(validId, Guid.Empty));
    }

    [Fact]
    public void Like_WhenIdsAreEmpty_ShouldThrowDomainException()
    {
        // Arrange
        var validId = Guid.NewGuid();

        // Act & Assert
        Assert.Throws<DomainException>(() => new Like(Guid.Empty, validId));
        Assert.Throws<DomainException>(() => new Like(validId, Guid.Empty));
    }

    [Fact]
    public void SoftDeletableEntity_WhenSoftDeletedMultipleTimes_ShouldBeIdempotent()
    {
        // Arrange
        var post = new Post(Guid.NewGuid(), MediaType.Photo, "/media/photos/sample.jpg");
        var firstDeleteAt = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.FromHours(3));
        var secondDeleteAt = firstDeleteAt.AddHours(2);

        // Act
        post.SoftDelete(firstDeleteAt);
        post.SoftDelete(secondDeleteAt);

        // Assert
        Assert.True(post.IsDeleted);
        Assert.Equal(firstDeleteAt.ToUniversalTime(), post.DeletedAt);
        Assert.Equal(firstDeleteAt.ToUniversalTime(), post.UpdatedAt);
    }

    [Fact]
    public void UserProfile_CountersAndUpdates_ShouldEnforceInvariants()
    {
        // Arrange
        var profile = new UserProfile(
            Guid.NewGuid(),
            " furkan_dev ",
            " Furkan ",
            " Backend Dev ",
            " /media/avatars/a.jpg ");
        var updateAt = DateTimeOffset.UtcNow;

        // Act
        profile.IncrementFollowerCount();
        profile.IncrementFollowingCount();
        profile.DecrementFollowerCount();
        profile.DecrementFollowingCount();
        profile.UpdateUserName("furkan_new", updateAt);
        profile.UpdateProfile("Furkan Yeni", "   ", updateAt);
        profile.UpdateAvatar(null, updateAt);

        // Assert
        Assert.Equal("furkan_new", profile.UserName);
        Assert.Equal("Furkan Yeni", profile.DisplayName);
        Assert.Null(profile.Bio);
        Assert.Null(profile.AvatarUrl);
        Assert.Equal(0, profile.FollowerCount);
        Assert.Equal(0, profile.FollowingCount);
        Assert.Equal(updateAt, profile.UpdatedAt);
        Assert.Throws<DomainException>(() => profile.DecrementFollowerCount());
        Assert.Throws<DomainException>(() => profile.DecrementFollowingCount());
        Assert.Throws<DomainException>(() => new UserProfile(Guid.Empty, "user", "User"));
        Assert.Throws<DomainException>(() => profile.UpdateUserName("   "));
        Assert.Throws<DomainException>(() => profile.UpdateProfile("Valid", new string('b', UserProfile.BioMaxLength + 1)));
    }

    [Fact]
    public void Post_WhenAudioUrlProvided_ShouldTrimAndValidateMaxLength()
    {
        // Arrange
        var authorId = Guid.NewGuid();
        var oversizedAudioUrl = "https://cdn.example.com/" + new string('a', Post.AudioUrlMaxLength);

        // Act
        var postWithAudio = new Post(
            authorId,
            MediaType.Photo,
            "/api/v1/media/photos/photo.jpg",
            audioUrl: "  /audio/sample-track.mp3  ");
        var postWithBlankAudio = new Post(
            authorId,
            MediaType.Photo,
            "/api/v1/media/photos/photo2.jpg",
            audioUrl: "   ");

        // Assert
        Assert.Equal("/audio/sample-track.mp3", postWithAudio.AudioUrl);
        Assert.Null(postWithBlankAudio.AudioUrl);
        Assert.Throws<DomainException>(() => new Post(
            authorId,
            MediaType.Photo,
            "/api/v1/media/photos/photo3.jpg",
            audioUrl: oversizedAudioUrl));
    }

    [Fact]
    public void Conversation_ShouldNormalizeParticipantsAndEnforceInvariants()
    {
        // Arrange
        var userA = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff");
        var userB = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var longContent = new string('m', Conversation.LastMessagePreviewMaxLength + 50);
        var utcNow = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.FromHours(3));

        // Act
        var conversation = new Conversation(userA, userB);
        conversation.UpdateLastMessage($"  {longContent}  ", utcNow);

        // Assert
        Assert.Equal(userB, conversation.ParticipantOneId);
        Assert.Equal(userA, conversation.ParticipantTwoId);
        Assert.True(conversation.IsParticipant(userA));
        Assert.True(conversation.IsParticipant(userB));
        Assert.False(conversation.IsParticipant(Guid.NewGuid()));
        Assert.Equal(userB, conversation.GetOtherParticipantId(userA));
        Assert.Equal(userA, conversation.GetOtherParticipantId(userB));
        Assert.Equal(Conversation.LastMessagePreviewMaxLength, conversation.LastMessagePreview!.Length);
        Assert.Equal(utcNow.ToUniversalTime(), conversation.LastMessageAt);

        Assert.Throws<DomainException>(() => new Conversation(userA, userA));
        Assert.Throws<DomainException>(() => new Conversation(Guid.Empty, userA));
        Assert.Throws<DomainException>(() => new Conversation(userA, Guid.Empty));
        Assert.Throws<DomainException>(() => conversation.GetOtherParticipantId(Guid.NewGuid()));
        Assert.Throws<DomainException>(() => conversation.UpdateLastMessage("   ", utcNow));
    }

    [Fact]
    public void Message_ShouldValidateInvariantsAndMarkAsReadIdempotently()
    {
        // Arrange
        var conversationId = Guid.NewGuid();
        var senderId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var firstReadAt = new DateTimeOffset(2026, 12, 20, 14, 0, 0, TimeSpan.FromHours(3));
        var secondReadAt = firstReadAt.AddMinutes(10);

        // Act
        var message = new Message(conversationId, senderId, recipientId, "  Merhaba dünya!  ");
        message.MarkAsRead(firstReadAt);
        message.MarkAsRead(secondReadAt);

        // Assert
        Assert.Equal("Merhaba dünya!", message.Content);
        Assert.True(message.IsRead);
        Assert.Equal(firstReadAt.ToUniversalTime(), message.ReadAt);

        Assert.Throws<DomainException>(() => new Message(Guid.Empty, senderId, recipientId, "Hi"));
        Assert.Throws<DomainException>(() => new Message(conversationId, Guid.Empty, recipientId, "Hi"));
        Assert.Throws<DomainException>(() => new Message(conversationId, senderId, Guid.Empty, "Hi"));
        Assert.Throws<DomainException>(() => new Message(conversationId, senderId, senderId, "Self"));
        Assert.Throws<DomainException>(() => new Message(conversationId, senderId, recipientId, "   "));
        Assert.Throws<DomainException>(() => new Message(
            conversationId,
            senderId,
            recipientId,
            new string('z', Message.ContentMaxLength + 1)));
    }
}
