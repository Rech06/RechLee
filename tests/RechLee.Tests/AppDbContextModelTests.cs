using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Logging;
using RechLee.Domain.Entities;
using RechLee.Domain.Enums;
using RechLee.Infrastructure.Identity;
using RechLee.Infrastructure.Persistence;

namespace RechLee.Tests;

/// <summary>
/// EF Core PostgreSQL model yapılandırmasını, indeks/kısıt tanımlarını ve query filter davranışını doğrular.
/// </summary>
public sealed class AppDbContextModelTests
{
    [Fact]
    public void NpgsqlModel_ShouldConfigureEntitiesIndexesCheckConstraintsRestrictAndQueryFilters()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql()
            .ConfigureWarnings(warnings => warnings.Throw(
                CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning))
            .Options;

        using var dbContext = new AppDbContext(options);

        // Act
        Assert.NotNull(dbContext.Model);
        var model = dbContext.GetService<IDesignTimeModel>().Model;

        // Assert: Entity sets exist
        var appUserType = model.FindEntityType(typeof(AppUser));
        var roleType = model.FindEntityType(typeof(IdentityRole<Guid>));
        var userProfileType = model.FindEntityType(typeof(UserProfile));
        var postType = model.FindEntityType(typeof(Post));
        var likeType = model.FindEntityType(typeof(Like));
        var commentType = model.FindEntityType(typeof(Comment));
        var followType = model.FindEntityType(typeof(Follow));
        var conversationType = model.FindEntityType(typeof(Conversation));
        var messageType = model.FindEntityType(typeof(Message));

        Assert.NotNull(appUserType);
        Assert.NotNull(roleType);
        Assert.NotNull(userProfileType);
        Assert.NotNull(postType);
        Assert.NotNull(likeType);
        Assert.NotNull(commentType);
        Assert.NotNull(followType);
        Assert.NotNull(conversationType);
        Assert.NotNull(messageType);

        // Assert: Shared PK 1-1 AppUser <-> UserProfile
        var sharedPkForeignKey = userProfileType.GetForeignKeys()
            .Single(fk => fk.PrincipalEntityType.ClrType == typeof(AppUser));
        Assert.True(sharedPkForeignKey.IsUnique);
        Assert.Equal(DeleteBehavior.Restrict, sharedPkForeignKey.DeleteBehavior);
        Assert.Equal(nameof(UserProfile.Id), Assert.Single(sharedPkForeignKey.Properties).Name);

        // Assert: MaxLength on all Domain string columns
        Assert.Equal(UserProfile.UserNameMaxLength, userProfileType.FindProperty(nameof(UserProfile.UserName))!.GetMaxLength());
        Assert.Equal(UserProfile.DisplayNameMaxLength, userProfileType.FindProperty(nameof(UserProfile.DisplayName))!.GetMaxLength());
        Assert.Equal(UserProfile.BioMaxLength, userProfileType.FindProperty(nameof(UserProfile.Bio))!.GetMaxLength());
        Assert.Equal(UserProfile.AvatarUrlMaxLength, userProfileType.FindProperty(nameof(UserProfile.AvatarUrl))!.GetMaxLength());

        Assert.Equal(Post.MediaUrlMaxLength, postType.FindProperty(nameof(Post.MediaUrl))!.GetMaxLength());
        Assert.Equal(Post.ThumbnailUrlMaxLength, postType.FindProperty(nameof(Post.ThumbnailUrl))!.GetMaxLength());
        Assert.Equal(Post.AudioUrlMaxLength, postType.FindProperty(nameof(Post.AudioUrl))!.GetMaxLength());
        Assert.Equal(Post.CaptionMaxLength, postType.FindProperty(nameof(Post.Caption))!.GetMaxLength());

        Assert.Equal(Comment.ContentMaxLength, commentType.FindProperty(nameof(Comment.Content))!.GetMaxLength());

        Assert.Equal(
            Conversation.LastMessagePreviewMaxLength,
            conversationType.FindProperty(nameof(Conversation.LastMessagePreview))!.GetMaxLength());

        Assert.Equal(Message.ContentMaxLength, messageType.FindProperty(nameof(Message.Content))!.GetMaxLength());

        // Assert: Indexes (unique, composite, descending, partial filter)
        var userNameIndex = userProfileType.GetIndexes()
            .Single(i => i.Properties.Select(p => p.Name).SequenceEqual([nameof(UserProfile.UserName)]));
        Assert.True(userNameIndex.IsUnique);

        var postFeedIndex = postType.GetIndexes()
            .Single(i => i.Properties.Select(p => p.Name).SequenceEqual([nameof(Post.CreatedAt), nameof(Post.Id)]));
        // EF Core tüm sütunları DESC olan indekslerde IsDescending özelliğini boş olmayan dizi yerine boş liste ([]) olarak saklar
        Assert.NotNull(postFeedIndex.IsDescending);
        Assert.Empty(postFeedIndex.IsDescending);
        Assert.Equal("\"IsDeleted\" = false", postFeedIndex.GetFilter());

        var postAuthorIndex = postType.GetIndexes()
            .Single(i => i.Properties.Select(p => p.Name).SequenceEqual([nameof(Post.AuthorId), nameof(Post.CreatedAt)]));
        Assert.Equal([false, true], postAuthorIndex.IsDescending);
        Assert.Equal("\"IsDeleted\" = false", postAuthorIndex.GetFilter());

        var postMediaIndex = postType.GetIndexes()
            .Single(i => i.Properties.Select(p => p.Name).SequenceEqual([nameof(Post.MediaType), nameof(Post.CreatedAt)]));
        Assert.Equal([false, true], postMediaIndex.IsDescending);
        Assert.Equal("\"IsDeleted\" = false", postMediaIndex.GetFilter());

        var commentPostIndex = commentType.GetIndexes()
            .Single(i => i.Properties.Select(p => p.Name).SequenceEqual([nameof(Comment.PostId), nameof(Comment.CreatedAt)]));
        Assert.Equal("\"IsDeleted\" = false", commentPostIndex.GetFilter());

        Assert.Contains(
            commentType.GetIndexes(),
            i => i.Properties.Select(p => p.Name).SequenceEqual([nameof(Comment.ParentCommentId)]));

        var likeUniqueIndex = likeType.GetIndexes()
            .Single(i => i.Properties.Select(p => p.Name).SequenceEqual([nameof(Like.PostId), nameof(Like.UserId)]));
        Assert.True(likeUniqueIndex.IsUnique);

        var followUniqueIndex = followType.GetIndexes()
            .Single(i => i.Properties.Select(p => p.Name).SequenceEqual([nameof(Follow.FollowerId), nameof(Follow.FollowingId)]));
        Assert.True(followUniqueIndex.IsUnique);

        var conversationParticipantsIndex = conversationType.GetIndexes()
            .Single(i => i.Properties.Select(p => p.Name).SequenceEqual(
                [nameof(Conversation.ParticipantOneId), nameof(Conversation.ParticipantTwoId)]));
        Assert.True(conversationParticipantsIndex.IsUnique);

        var conversationLastMessageIndex = conversationType.GetIndexes()
            .Single(i => i.Properties.Select(p => p.Name).SequenceEqual([nameof(Conversation.LastMessageAt)]));
        Assert.NotNull(conversationLastMessageIndex.IsDescending);

        var messageConversationIndex = messageType.GetIndexes()
            .Single(i => i.Properties.Select(p => p.Name).SequenceEqual(
                [nameof(Message.ConversationId), nameof(Message.CreatedAt), nameof(Message.Id)]));
        Assert.Equal([false, true, true], messageConversationIndex.IsDescending);
        Assert.Equal("\"IsDeleted\" = false", messageConversationIndex.GetFilter());

        var messageUnreadIndex = messageType.GetIndexes()
            .Single(i => i.Properties.Select(p => p.Name).SequenceEqual([nameof(Message.RecipientId), nameof(Message.IsRead)]));
        Assert.Equal("\"IsDeleted\" = false", messageUnreadIndex.GetFilter());

        // Assert: CHECK constraints
        var userChecks = userProfileType.GetCheckConstraints().Select(c => c.Sql).ToArray();
        Assert.Contains("\"FollowerCount\" >= 0", userChecks);
        Assert.Contains("\"FollowingCount\" >= 0", userChecks);

        var postChecks = postType.GetCheckConstraints().Select(c => c.Sql).ToArray();
        Assert.Contains("\"LikeCount\" >= 0", postChecks);
        Assert.Contains("\"CommentCount\" >= 0", postChecks);

        var followChecks = followType.GetCheckConstraints().Select(c => c.Sql).ToArray();
        Assert.Contains("\"FollowerId\" <> \"FollowingId\"", followChecks);

        var conversationChecks = conversationType.GetCheckConstraints().Select(c => c.Sql).ToArray();
        Assert.Contains("\"ParticipantOneId\" <> \"ParticipantTwoId\"", conversationChecks);

        var messageChecks = messageType.GetCheckConstraints().Select(c => c.Sql).ToArray();
        Assert.Contains("\"SenderId\" <> \"RecipientId\"", messageChecks);

        // Assert: DeleteBehavior.Restrict on all Domain foreign keys
        var domainEntityTypes = new[]
        {
            userProfileType,
            postType,
            likeType,
            commentType,
            followType,
            conversationType,
            messageType
        };
        foreach (var entityType in domainEntityTypes)
        {
            foreach (var foreignKey in entityType.GetForeignKeys())
            {
                Assert.Equal(DeleteBehavior.Restrict, foreignKey.DeleteBehavior);
            }
        }

        // Assert: Global query filters exist on soft-deletable entities and edge tables
        Assert.NotEmpty(userProfileType.GetDeclaredQueryFilters());
        Assert.NotEmpty(postType.GetDeclaredQueryFilters());
        Assert.NotEmpty(commentType.GetDeclaredQueryFilters());
        Assert.NotEmpty(likeType.GetDeclaredQueryFilters());
        Assert.NotEmpty(followType.GetDeclaredQueryFilters());
        Assert.NotEmpty(conversationType.GetDeclaredQueryFilters());
        Assert.NotEmpty(messageType.GetDeclaredQueryFilters());

        // Assert: PostgreSQL DDL script includes descending partial indexes and check constraints
        var createScript = dbContext.Database.GenerateCreateScript();
        Assert.Contains("\"CreatedAt\" DESC, \"Id\" DESC", createScript);
        Assert.Contains("\"AuthorId\", \"CreatedAt\" DESC", createScript);
        Assert.Contains("\"MediaType\", \"CreatedAt\" DESC", createScript);
        Assert.Contains("\"LastMessageAt\" DESC", createScript);
        Assert.Contains("\"ConversationId\", \"CreatedAt\" DESC, \"Id\" DESC", createScript);
        Assert.Contains("WHERE \"IsDeleted\" = false", createScript);
        Assert.Contains("CHECK (\"FollowerId\" <> \"FollowingId\")", createScript);
        Assert.Contains("CHECK (\"ParticipantOneId\" <> \"ParticipantTwoId\")", createScript);
        Assert.Contains("CHECK (\"SenderId\" <> \"RecipientId\")", createScript);
    }

    [Fact]
    public async Task InMemoryQueries_WhenEntitiesSoftDeleted_ShouldFilterWithout10622Warning()
    {
        // Arrange
        var loggedEvents = new List<EventId>();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"model-filter-test-{Guid.NewGuid()}")
            .ConfigureWarnings(warnings => warnings.Throw(
                CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning))
            .LogTo(
                (_, _) => true,
                eventData => loggedEvents.Add(eventData.EventId))
            .Options;

        await using var dbContext = new AppDbContext(options);

        var user1Id = Guid.NewGuid();
        var user2Id = Guid.NewGuid();
        var user1 = new AppUser { Id = user1Id, UserName = "alice", Email = "alice@rechlee.local" };
        var user2 = new AppUser { Id = user2Id, UserName = "bob", Email = "bob@rechlee.local" };
        var profile1 = new UserProfile(user1Id, "alice", "Alice");
        var profile2 = new UserProfile(user2Id, "bob", "Bob");

        var post1 = new Post(user1Id, MediaType.Photo, "/media/photos/p1.jpg");
        var post2 = new Post(user2Id, MediaType.Photo, "/media/photos/p2.jpg");
        var comment1 = new Comment(post1.Id, user2Id, "Görünür yorum");
        var comment2 = new Comment(post2.Id, user1Id, "Silinecek yorum");
        var like1 = new Like(post1.Id, user2Id);
        var like2 = new Like(post2.Id, user1Id);
        var follow1 = new Follow(user2Id, user1Id);
        var follow2 = new Follow(user1Id, user2Id);
        var conversation = new Conversation(user1Id, user2Id);
        var message = new Message(conversation.Id, user1Id, user2Id, "Merhaba");

        dbContext.Users.AddRange(user1, user2);
        dbContext.UserProfiles.AddRange(profile1, profile2);
        dbContext.Posts.AddRange(post1, post2);
        dbContext.Comments.AddRange(comment1, comment2);
        dbContext.Likes.AddRange(like1, like2);
        dbContext.Follows.AddRange(follow1, follow2);
        dbContext.Conversations.Add(conversation);
        dbContext.Messages.Add(message);
        await dbContext.SaveChangesAsync();

        // Act: Soft delete post2, comment2, and profile2
        var utcNow = DateTimeOffset.UtcNow;
        post2.SoftDelete(utcNow);
        comment2.SoftDelete(utcNow);
        profile2.SoftDelete(utcNow);
        await dbContext.SaveChangesAsync();

        var activeUsersWithProfiles = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.UserProfile)
            .ToListAsync();

        var activeProfiles = await dbContext.UserProfiles.AsNoTracking().ToListAsync();
        var activePosts = await dbContext.Posts.AsNoTracking().ToListAsync();
        var activeComments = await dbContext.Comments.AsNoTracking().ToListAsync();
        var activeLikes = await dbContext.Likes.AsNoTracking().ToListAsync();
        var activeFollows = await dbContext.Follows.AsNoTracking().ToListAsync();
        var activeConversations = await dbContext.Conversations.AsNoTracking().ToListAsync();
        var activeMessages = await dbContext.Messages.AsNoTracking().ToListAsync();
        var allPostsIgnoringFilters = await dbContext.Posts.IgnoreQueryFilters().AsNoTracking().ToListAsync();

        // Assert
        Assert.DoesNotContain(
            CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning,
            loggedEvents);
        Assert.Equal(2, activeUsersWithProfiles.Count);
        Assert.Single(activeProfiles);
        Assert.Equal(profile1.Id, activeProfiles[0].Id);
        Assert.Single(activePosts);
        Assert.Equal(post1.Id, activePosts[0].Id);
        Assert.Single(activeComments);
        Assert.Equal(comment1.Id, activeComments[0].Id);
        Assert.Empty(activeLikes);   // like1 user2 (deleted), like2 post2 (deleted)
        Assert.Empty(activeFollows); // both involve profile2 (deleted)
        Assert.Empty(activeConversations); // involves profile2 (deleted)
        Assert.Empty(activeMessages); // involves profile2 (deleted)
        Assert.Equal(2, allPostsIgnoringFilters.Count);
    }
}
