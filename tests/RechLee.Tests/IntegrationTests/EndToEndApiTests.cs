using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using RechLee.Application.Common;
using RechLee.Application.DTOs.Admin;
using RechLee.Application.DTOs.Auth;
using RechLee.Application.DTOs.Comments;
using RechLee.Application.DTOs.Likes;
using RechLee.Application.DTOs.Messages;
using RechLee.Application.DTOs.Posts;
using RechLee.Application.DTOs.Users;

namespace RechLee.Tests.IntegrationTests;

/// <summary>
/// WebApplicationFactory ile uçtan uca kimlik doğrulama, medya, akış, IDOR, admin ve ProblemDetails testlerini çalıştırır.
/// </summary>
public sealed class EndToEndApiTests
{
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task AuthFlow_RegisterLoginMeRefreshAndReuseDetection_ShouldRotateAndRevokeFamilyOnReuse()
    {
        using var factory = new RechLeeWebApplicationFactory();
        using var client = factory.CreateClient();

        // 1. Register
        var registerRequest = new RegisterRequest("alice_it", "alice@rechlee.local", "Alice IT", "StrongP@ss1");
        var registerResponse = await client.PostAsJsonAsync("/api/v1/auth/register", registerRequest);
        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);

        var registeredAuth = await registerResponse.Content.ReadFromJsonAsync<AuthResponse>(_jsonOptions);
        Assert.NotNull(registeredAuth);
        Assert.False(string.IsNullOrWhiteSpace(registeredAuth.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(registeredAuth.RefreshToken));
        Assert.Equal("alice_it", registeredAuth.User.UserName);
        Assert.Contains("User", registeredAuth.User.Roles);

        // 2. Me
        using var meRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        meRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", registeredAuth.AccessToken);
        var meResponse = await client.SendAsync(meRequest);
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);

        var me = await meResponse.Content.ReadFromJsonAsync<AuthUserDto>(_jsonOptions);
        Assert.NotNull(me);
        Assert.Equal(registeredAuth.User.Id, me.Id);
        Assert.Equal("alice_it", me.UserName);

        // 3. Login
        var loginResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("alice_it", "StrongP@ss1"));
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var loginAuth = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>(_jsonOptions);
        Assert.NotNull(loginAuth);
        var rt1 = loginAuth.RefreshToken;

        // 4. Refresh rotation (rt1 -> rt2)
        var refresh1Response = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new RefreshTokenRequest(rt1));
        Assert.Equal(HttpStatusCode.OK, refresh1Response.StatusCode);

        var refresh1Auth = await refresh1Response.Content.ReadFromJsonAsync<AuthResponse>(_jsonOptions);
        Assert.NotNull(refresh1Auth);
        var rt2 = refresh1Auth.RefreshToken;
        Assert.NotEqual(rt1, rt2);

        // 5. Reuse revoked rt1 -> 401 ProblemDetails and revokes whole family
        var reuseResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new RefreshTokenRequest(rt1));
        Assert.Equal(HttpStatusCode.Unauthorized, reuseResponse.StatusCode);
        await AssertProblemDetailsFieldsAsync(reuseResponse, HttpStatusCode.Unauthorized, "UNAUTHORIZED");

        // 6. Trying rt2 from same family -> 401 (family revoked!)
        var childAfterReuseResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new RefreshTokenRequest(rt2));
        Assert.Equal(HttpStatusCode.Unauthorized, childAfterReuseResponse.StatusCode);

        // 7. New login + Logout -> revokes refresh token so subsequent refresh returns 401
        var secondLoginResp = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("alice_it", "StrongP@ss1"));
        Assert.Equal(HttpStatusCode.OK, secondLoginResp.StatusCode);
        var secondLoginAuth = await secondLoginResp.Content.ReadFromJsonAsync<AuthResponse>(_jsonOptions);
        Assert.NotNull(secondLoginAuth);

        using var logoutReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout")
        {
            Content = JsonContent.Create(new LogoutRequest(secondLoginAuth.RefreshToken))
        };
        logoutReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secondLoginAuth.AccessToken);
        var logoutResp = await client.SendAsync(logoutReq);
        Assert.Equal(HttpStatusCode.NoContent, logoutResp.StatusCode);

        var postLogoutRefreshResp = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new RefreshTokenRequest(secondLoginAuth.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, postLogoutRefreshResp.StatusCode);
    }

    [Fact]
    public async Task AdminAuthorization_ShouldForbidRegularUserAndAllowAdminModeration()
    {
        using var factory = new RechLeeWebApplicationFactory();
        using var client = factory.CreateClient();

        // Anonymous -> 401
        var anonResponse = await client.GetAsync("/api/v1/admin/overview");
        Assert.Equal(HttpStatusCode.Unauthorized, anonResponse.StatusCode);

        // Regular user -> 403
        await RegisterAndSetBearerAsync(client, "regular_usr", "regular@rechlee.local", "Regular");
        var regularOverviewResponse = await client.GetAsync("/api/v1/admin/overview");
        Assert.Equal(HttpStatusCode.Forbidden, regularOverviewResponse.StatusCode);
        await AssertProblemDetailsFieldsAsync(regularOverviewResponse, HttpStatusCode.Forbidden, "FORBIDDEN_ACTION");

        // Regular user creates a photo post and adds a comment
        var createdPost = await UploadPhotoPostAsync(client, "Moderated post");
        var commentResp = await client.PostAsJsonAsync(
            $"/api/v1/posts/{createdPost.Id}/comments",
            new CreateCommentRequest("Moderasyon öncesi yorum"));
        Assert.Equal(HttpStatusCode.Created, commentResp.StatusCode);

        // Promote a second user to Admin and re-login so Admin claim is issued in JWT
        var adminUserAuth = await RegisterAndSetBearerAsync(client, "admin_it", "admin@rechlee.local", "Admin");
        await factory.PromoteUserToAdminAsync(adminUserAuth.User.Id);

        var adminLoginResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("admin_it", "StrongP@ss1"));
        Assert.Equal(HttpStatusCode.OK, adminLoginResponse.StatusCode);
        var adminAuth = await adminLoginResponse.Content.ReadFromJsonAsync<AuthResponse>(_jsonOptions);
        Assert.NotNull(adminAuth);
        Assert.Contains("Admin", adminAuth.User.Roles);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

        // Admin overview -> 200 (1 active post, 1 active comment)
        var adminOverviewResponse = await client.GetAsync("/api/v1/admin/overview");
        Assert.Equal(HttpStatusCode.OK, adminOverviewResponse.StatusCode);
        var overview = await adminOverviewResponse.Content.ReadFromJsonAsync<AdminOverviewDto>(_jsonOptions);
        Assert.NotNull(overview);
        Assert.Equal(2, overview.TotalUsers);
        Assert.Equal(1, overview.TotalPosts);
        Assert.Equal(1, overview.TotalPhotos);
        Assert.Equal(1, overview.TotalComments);

        // Admin moderation delete -> 204
        var deleteResponse = await client.DeleteAsync($"/api/v1/admin/posts/{createdPost.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var getDeletedResponse = await client.GetAsync($"/api/v1/posts/{createdPost.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getDeletedResponse.StatusCode);

        // Overview after soft-deleting post must exclude comments under deleted post
        var overviewAfterDelete = await client.GetFromJsonAsync<AdminOverviewDto>("/api/v1/admin/overview", _jsonOptions);
        Assert.NotNull(overviewAfterDelete);
        Assert.Equal(0, overviewAfterDelete.TotalPosts);
        Assert.Equal(0, overviewAfterDelete.TotalComments);
    }

    [Fact]
    public async Task MediaUploadAndRangeServing_ShouldValidateMagicBytesAndServe206PartialContent()
    {
        using var factory = new RechLeeWebApplicationFactory();
        using var client = factory.CreateClient();

        await RegisterAndSetBearerAsync(client, "creator_it", "creator@rechlee.local", "Creator");

        // 1. Valid PNG photo upload -> 201
        var photoPost = await UploadPhotoPostAsync(client, "Valid PNG");
        Assert.Equal("Photo", photoPost.MediaType);

        // 2. Valid MP4 + PNG thumbnail upload -> 201
        var mp4Bytes = TestMediaFactory.CreateValidMp4(64);
        var pngThumbBytes = TestMediaFactory.CreateValidPng(32);
        using (var form = new MultipartFormDataContent())
        {
            var videoContent = new ByteArrayContent(mp4Bytes);
            videoContent.Headers.ContentType = new MediaTypeHeaderValue("video/mp4");
            form.Add(videoContent, "file", "reel.mp4");

            var thumbContent = new ByteArrayContent(pngThumbBytes);
            thumbContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(thumbContent, "thumbnail", "thumb.png");

            form.Add(new StringContent("First reel"), "caption");
            form.Add(new StringContent("15"), "durationSeconds");

            var reelResponse = await client.PostAsync("/api/v1/posts", form);
            Assert.Equal(HttpStatusCode.Created, reelResponse.StatusCode);

            var reelPost = await reelResponse.Content.ReadFromJsonAsync<PostDto>(_jsonOptions);
            Assert.NotNull(reelPost);
            Assert.Equal("ReelsVideo", reelPost.MediaType);
            Assert.NotNull(reelPost.ThumbnailUrl);
            Assert.Equal(15, reelPost.DurationSeconds);

            // Reels endpoint returns only ReelsVideo (not the Photo post)
            var reelsFeed = await client.GetFromJsonAsync<CursorPagedResponse<PostDto>>("/api/v1/posts/reels", _jsonOptions);
            Assert.NotNull(reelsFeed);
            var singleReel = Assert.Single(reelsFeed.Items);
            Assert.Equal(reelPost.Id, singleReel.Id);

            // User profile posts endpoint with mediaType filter
            var userPhotos = await client.GetFromJsonAsync<CursorPagedResponse<PostDto>>(
                "/api/v1/users/creator_it/posts?mediaType=Photo",
                _jsonOptions);
            Assert.NotNull(userPhotos);
            var singlePhoto = Assert.Single(userPhotos.Items);
            Assert.Equal(photoPost.Id, singlePhoto.Id);

            // Range request -> 206 Partial Content + X-Content-Type-Options: nosniff
            using var rangeReq = new HttpRequestMessage(HttpMethod.Get, reelPost.MediaUrl);
            rangeReq.Headers.Range = new RangeHeaderValue(0, 9);
            var rangeResp = await client.SendAsync(rangeReq);

            Assert.Equal(HttpStatusCode.PartialContent, rangeResp.StatusCode);
            Assert.Equal("nosniff", rangeResp.Headers.GetValues("X-Content-Type-Options").Single());
            var rangeData = await rangeResp.Content.ReadAsByteArrayAsync();
            Assert.Equal(10, rangeData.Length);
            Assert.Equal(mp4Bytes[..10], rangeData);

            // Thumbnail fetch -> 200 OK + nosniff
            var thumbResp = await client.GetAsync(reelPost.ThumbnailUrl);
            Assert.Equal(HttpStatusCode.OK, thumbResp.StatusCode);
            Assert.Equal("nosniff", thumbResp.Headers.GetValues("X-Content-Type-Options").Single());
        }

        // 3. Video without thumbnail -> 400
        using (var missingThumbForm = new MultipartFormDataContent())
        {
            var videoContent = new ByteArrayContent(mp4Bytes);
            videoContent.Headers.ContentType = new MediaTypeHeaderValue("video/mp4");
            missingThumbForm.Add(videoContent, "file", "reel.mp4");
            missingThumbForm.Add(new StringContent("12"), "durationSeconds");

            var resp = await client.PostAsync("/api/v1/posts", missingThumbForm);
            Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        }

        // 4. SVG upload -> 400
        using (var svgForm = new MultipartFormDataContent())
        {
            var svgContent = new ByteArrayContent(TestMediaFactory.CreateFakeSvgPayload());
            svgContent.Headers.ContentType = new MediaTypeHeaderValue("image/svg+xml");
            svgForm.Add(svgContent, "file", "xss.svg");

            var resp = await client.PostAsync("/api/v1/posts", svgForm);
            Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        }

        // 5. Spoofed .jpg containing <svg> magic bytes -> 400
        using (var fakeJpgForm = new MultipartFormDataContent())
        {
            var fakeContent = new ByteArrayContent(TestMediaFactory.CreateFakeSvgPayload());
            fakeContent.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            fakeJpgForm.Add(fakeContent, "file", "disguised.jpg");

            var resp = await client.PostAsync("/api/v1/posts", fakeJpgForm);
            Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        }
    }

    [Fact]
    public async Task FeedSearchAndCursorPagination_ShouldFilterFollowingSearchAndPaginateWithoutDuplicatesOrLoss()
    {
        using var factory = new RechLeeWebApplicationFactory();
        using var client = factory.CreateClient();

        // Anonymous feed=following -> 401
        var anonFollowingResp = await client.GetAsync("/api/v1/posts?feed=following");
        Assert.Equal(HttpStatusCode.Unauthorized, anonFollowingResp.StatusCode);

        // Register Bob and Charlie and create posts
        var bob = await RegisterAndSetBearerAsync(client, "bob_feed", "bob@rechlee.local", "Bob");
        var bobPost1 = await UploadPhotoPostAsync(client, "RechSearch alpha");
        await Task.Delay(5);
        var bobPost2 = await UploadPhotoPostAsync(client, "RechSearch beta");
        await Task.Delay(5);
        var bobPost3 = await UploadPhotoPostAsync(client, "Normal post");

        await RegisterAndSetBearerAsync(client, "charlie_feed", "charlie@rechlee.local", "Charlie");
        var charliePost = await UploadPhotoPostAsync(client, "Charlie unrelated");

        // Register Alice and follow Bob only
        await RegisterAndSetBearerAsync(client, "alice_feed", "alice_f@rechlee.local", "Alice");
        var followResp = await client.PostAsync($"/api/v1/users/{bob.User.Id}/follow", content: null);
        Assert.Equal(HttpStatusCode.OK, followResp.StatusCode);

        // Alice feed=following -> only Bob's 3 posts
        var followingResp = await client.GetAsync("/api/v1/posts?feed=following&limit=10");
        Assert.Equal(HttpStatusCode.OK, followingResp.StatusCode);
        var followingPage = await followingResp.Content.ReadFromJsonAsync<CursorPagedResponse<PostDto>>(_jsonOptions);
        Assert.NotNull(followingPage);
        Assert.Equal(3, followingPage.Items.Count);
        Assert.All(followingPage.Items, p => Assert.Equal(bob.User.Id, p.Author.Id));
        Assert.DoesNotContain(followingPage.Items, p => p.Id == charliePost.Id);

        // Search q=RechSearch -> 2 matching posts
        var searchResp = await client.GetAsync("/api/v1/posts?feed=explore&q=RechSearch");
        Assert.Equal(HttpStatusCode.OK, searchResp.StatusCode);
        var searchPage = await searchResp.Content.ReadFromJsonAsync<CursorPagedResponse<PostDto>>(_jsonOptions);
        Assert.NotNull(searchPage);
        Assert.Equal(2, searchPage.Items.Count);

        // Cursor pagination across all 4 explore posts with limit=2 (zero duplicates, zero loss)
        var collectedIds = new List<Guid>();
        string? cursor = null;
        do
        {
            var url = cursor is null
                ? "/api/v1/posts?feed=explore&limit=2"
                : $"/api/v1/posts?feed=explore&limit=2&cursor={Uri.EscapeDataString(cursor)}";

            var pageResp = await client.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, pageResp.StatusCode);
            var page = await pageResp.Content.ReadFromJsonAsync<CursorPagedResponse<PostDto>>(_jsonOptions);
            Assert.NotNull(page);

            collectedIds.AddRange(page.Items.Select(i => i.Id));
            cursor = page.HasMore ? page.NextCursor : null;
        } while (cursor is not null);

        Assert.Equal(4, collectedIds.Count);
        Assert.Equal(4, collectedIds.Distinct().Count());
        Assert.Contains(bobPost1.Id, collectedIds);
        Assert.Contains(bobPost2.Id, collectedIds);
        Assert.Contains(bobPost3.Id, collectedIds);
        Assert.Contains(charliePost.Id, collectedIds);
    }

    [Fact]
    public async Task LikesCommentsAndIdor_ShouldEnforceDepthAndOwnershipRules()
    {
        using var factory = new RechLeeWebApplicationFactory();
        using var client = factory.CreateClient();

        var owner = await RegisterAndSetBearerAsync(client, "owner_it", "owner@rechlee.local", "Owner");
        var post = await UploadPhotoPostAsync(client, "Comment and like target");

        await RegisterAndSetBearerAsync(client, "commenter_it", "commenter@rechlee.local", "Commenter");

        // Idempotent Like (2 calls -> LikeCount stays 1)
        var like1 = await client.PostAsync($"/api/v1/posts/{post.Id}/likes", null);
        var like2 = await client.PostAsync($"/api/v1/posts/{post.Id}/likes", null);
        Assert.Equal(HttpStatusCode.OK, like1.StatusCode);
        Assert.Equal(HttpStatusCode.OK, like2.StatusCode);
        var likeStatus = await like2.Content.ReadFromJsonAsync<LikeStatusDto>(_jsonOptions);
        Assert.NotNull(likeStatus);
        Assert.True(likeStatus.IsLiked);
        Assert.Equal(1, likeStatus.LikeCount);

        // Unlike -> LikeCount = 0
        var unlike = await client.DeleteAsync($"/api/v1/posts/{post.Id}/likes");
        Assert.Equal(HttpStatusCode.OK, unlike.StatusCode);
        var unlikeStatus = await unlike.Content.ReadFromJsonAsync<LikeStatusDto>(_jsonOptions);
        Assert.NotNull(unlikeStatus);
        Assert.False(unlikeStatus.IsLiked);
        Assert.Equal(0, unlikeStatus.LikeCount);

        // Root comment -> 201
        var rootResp = await client.PostAsJsonAsync(
            $"/api/v1/posts/{post.Id}/comments",
            new CreateCommentRequest("Harika gönderi"));
        Assert.Equal(HttpStatusCode.Created, rootResp.StatusCode);
        var rootComment = await rootResp.Content.ReadFromJsonAsync<CommentDto>(_jsonOptions);
        Assert.NotNull(rootComment);

        // 1st-level reply -> 201
        var replyResp = await client.PostAsJsonAsync(
            $"/api/v1/posts/{post.Id}/comments",
            new CreateCommentRequest("Katılıyorum!", rootComment.Id));
        Assert.Equal(HttpStatusCode.Created, replyResp.StatusCode);
        var replyComment = await replyResp.Content.ReadFromJsonAsync<CommentDto>(_jsonOptions);
        Assert.NotNull(replyComment);

        // 2nd-level reply -> 422
        var nestedReplyResp = await client.PostAsJsonAsync(
            $"/api/v1/posts/{post.Id}/comments",
            new CreateCommentRequest("Yanıta yanıt", replyComment.Id));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, nestedReplyResp.StatusCode);
        await AssertProblemDetailsFieldsAsync(nestedReplyResp, HttpStatusCode.UnprocessableEntity, "MAX_COMMENT_DEPTH_EXCEEDED");

        // Verify comments tree
        var commentsListResp = await client.GetAsync($"/api/v1/posts/{post.Id}/comments");
        Assert.Equal(HttpStatusCode.OK, commentsListResp.StatusCode);
        var commentsPage = await commentsListResp.Content.ReadFromJsonAsync<CursorPagedResponse<CommentDto>>(_jsonOptions);
        Assert.NotNull(commentsPage);
        var loadedRoot = Assert.Single(commentsPage.Items);
        Assert.Single(loadedRoot.Replies);

        // 3rd-party IDOR checks -> 403 for deleting post or comment
        await RegisterAndSetBearerAsync(client, "stranger_it", "stranger@rechlee.local", "Stranger");
        var strangerDeletePost = await client.DeleteAsync($"/api/v1/posts/{post.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, strangerDeletePost.StatusCode);

        var strangerDeleteComment = await client.DeleteAsync($"/api/v1/comments/{rootComment.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, strangerDeleteComment.StatusCode);

        // Post owner deletes commenter's comment on owner's post -> 204
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", owner.AccessToken);
        var ownerDeleteComment = await client.DeleteAsync($"/api/v1/comments/{rootComment.Id}");
        Assert.Equal(HttpStatusCode.NoContent, ownerDeleteComment.StatusCode);

        var afterDeleteCommentsResp = await client.GetAsync($"/api/v1/posts/{post.Id}/comments");
        var afterDeletePage = await afterDeleteCommentsResp.Content.ReadFromJsonAsync<CursorPagedResponse<CommentDto>>(_jsonOptions);
        Assert.NotNull(afterDeletePage);
        Assert.Empty(afterDeletePage.Items);
    }

    [Fact]
    public async Task UsersProfileAvatarAndFollow_ShouldSyncUserNameAndManageFollowers()
    {
        using var factory = new RechLeeWebApplicationFactory();
        using var client = factory.CreateClient();

        var bob = await RegisterAndSetBearerAsync(client, "bob_prof", "bob_p@rechlee.local", "Bob P");
        var alice = await RegisterAndSetBearerAsync(client, "alice_prof", "alice_p@rechlee.local", "Alice P");

        // Update Alice's username, displayName, bio -> syncs AppUser + UserProfile
        var updateResp = await client.PutAsJsonAsync(
            "/api/v1/users/me",
            new UpdateProfileRequest("alice_updated", "Alice Updated", "Mobil & Reels sever"));
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
        var updatedProfile = await updateResp.Content.ReadFromJsonAsync<UserProfileDto>(_jsonOptions);
        Assert.NotNull(updatedProfile);
        Assert.Equal("alice_updated", updatedProfile.UserName);
        Assert.Equal("Alice Updated", updatedProfile.DisplayName);
        Assert.Equal("Mobil & Reels sever", updatedProfile.Bio);

        // Verify Auth/me reflects synced UserName
        var meResp = await client.GetFromJsonAsync<AuthUserDto>("/api/v1/auth/me", _jsonOptions);
        Assert.NotNull(meResp);
        Assert.Equal("alice_updated", meResp.UserName);

        // Update avatar
        using (var avatarForm = new MultipartFormDataContent())
        {
            var pngContent = new ByteArrayContent(TestMediaFactory.CreateValidPng(48));
            pngContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            avatarForm.Add(pngContent, "file", "avatar.png");

            var avatarResp = await client.PutAsync("/api/v1/users/me/avatar", avatarForm);
            Assert.Equal(HttpStatusCode.OK, avatarResp.StatusCode);
            var withAvatar = await avatarResp.Content.ReadFromJsonAsync<UserProfileDto>(_jsonOptions);
            Assert.NotNull(withAvatar);
            Assert.NotNull(withAvatar.AvatarUrl);

            var avatarFetch = await client.GetAsync(withAvatar.AvatarUrl);
            Assert.Equal(HttpStatusCode.OK, avatarFetch.StatusCode);
        }

        // Self-follow -> 422
        var selfFollowResp = await client.PostAsync($"/api/v1/users/{alice.User.Id}/follow", null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, selfFollowResp.StatusCode);
        await AssertProblemDetailsFieldsAsync(selfFollowResp, HttpStatusCode.UnprocessableEntity, "SELF_FOLLOW_NOT_ALLOWED");

        // Follow Bob
        var followResp = await client.PostAsync($"/api/v1/users/{bob.User.Id}/follow", null);
        Assert.Equal(HttpStatusCode.OK, followResp.StatusCode);
        var followStatus = await followResp.Content.ReadFromJsonAsync<FollowStatusDto>(_jsonOptions);
        Assert.NotNull(followStatus);
        Assert.True(followStatus.IsFollowing);
        Assert.Equal(1, followStatus.FollowerCount);

        // Followers & Following lists
        var bobFollowers = await client.GetFromJsonAsync<CursorPagedResponse<UserSummaryDto>>(
            "/api/v1/users/bob_prof/followers",
            _jsonOptions);
        Assert.NotNull(bobFollowers);
        Assert.Single(bobFollowers.Items);
        Assert.Equal("alice_updated", bobFollowers.Items[0].UserName);

        var aliceFollowing = await client.GetFromJsonAsync<CursorPagedResponse<UserSummaryDto>>(
            "/api/v1/users/alice_updated/following",
            _jsonOptions);
        Assert.NotNull(aliceFollowing);
        Assert.Single(aliceFollowing.Items);
        Assert.Equal("bob_prof", aliceFollowing.Items[0].UserName);

        // Search users
        var searchResult = await client.GetFromJsonAsync<CursorPagedResponse<UserSummaryDto>>(
            "/api/v1/users/search?q=bob_prof",
            _jsonOptions);
        Assert.NotNull(searchResult);
        Assert.Single(searchResult.Items);
        Assert.Equal(bob.User.Id, searchResult.Items[0].Id);

        // Unfollow Bob
        var unfollowResp = await client.DeleteAsync($"/api/v1/users/{bob.User.Id}/follow");
        Assert.Equal(HttpStatusCode.OK, unfollowResp.StatusCode);
        var unfollowStatus = await unfollowResp.Content.ReadFromJsonAsync<FollowStatusDto>(_jsonOptions);
        Assert.NotNull(unfollowStatus);
        Assert.False(unfollowStatus.IsFollowing);
        Assert.Equal(0, unfollowStatus.FollowerCount);
    }

    [Fact]
    public async Task SwaggerAndProblemDetails_ShouldExposeOpenApiJsonAndStandardErrorFields()
    {
        using var factory = new RechLeeWebApplicationFactory();
        using var client = factory.CreateClient();

        // 1. Swagger OpenAPI JSON -> 200 OK
        var swaggerResp = await client.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, swaggerResp.StatusCode);
        var swaggerJson = await swaggerResp.Content.ReadAsStringAsync();
        Assert.Contains("\"openapi\"", swaggerJson, StringComparison.Ordinal);
        Assert.Contains("/api/v1/auth/login", swaggerJson, StringComparison.Ordinal);
        Assert.Contains("Bearer", swaggerJson, StringComparison.Ordinal);

        // 2. 404 ProblemDetails fields
        var notFoundResp = await client.GetAsync($"/api/v1/posts/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, notFoundResp.StatusCode);
        await AssertProblemDetailsFieldsAsync(notFoundResp, HttpStatusCode.NotFound, "POST_NOT_FOUND");

        // 3. CORS policy allows configured origin and omits untrusted origin
        using var allowedCorsReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/posts");
        allowedCorsReq.Headers.Add("Origin", "http://localhost:3000");
        var allowedCorsResp = await client.SendAsync(allowedCorsReq);
        Assert.Equal(HttpStatusCode.OK, allowedCorsResp.StatusCode);
        Assert.Equal("http://localhost:3000", allowedCorsResp.Headers.GetValues("Access-Control-Allow-Origin").Single());

        using var deniedCorsReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/posts");
        deniedCorsReq.Headers.Add("Origin", "https://evil.example.com");
        var deniedCorsResp = await client.SendAsync(deniedCorsReq);
        Assert.Equal(HttpStatusCode.OK, deniedCorsResp.StatusCode);
        Assert.False(deniedCorsResp.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task EmptyJwtKey_ShouldStartSafelyAndRejectBearerTokens()
    {
        using var factory = new RechLeeWebApplicationFactory(jwtKeyOverride: string.Empty);
        using var client = factory.CreateClient();

        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.e30.invalid");
        var resp = await client.SendAsync(req);

        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task RawNullJsonPayload_ShouldReturn400ValidationProblemDetails()
    {
        using var factory = new RechLeeWebApplicationFactory();
        using var client = factory.CreateClient();

        using var nullRegisterContent = new StringContent(
            """{"userName":null,"email":null,"displayName":null,"password":null}""",
            System.Text.Encoding.UTF8,
            "application/json");
        var nullRegisterResp = await client.PostAsync("/api/v1/auth/register", nullRegisterContent);
        Assert.Equal(HttpStatusCode.BadRequest, nullRegisterResp.StatusCode);
        await AssertProblemDetailsFieldsAsync(nullRegisterResp, HttpStatusCode.BadRequest, "VALIDATION_ERROR");

        await RegisterAndSetBearerAsync(client, "null_json_user", "nulljson@rechlee.local", "Null Json");
        var post = await UploadPhotoPostAsync(client, "Target post");

        using var nullCommentContent = new StringContent(
            """{"content":null,"parentCommentId":null}""",
            System.Text.Encoding.UTF8,
            "application/json");
        var nullCommentResp = await client.PostAsync($"/api/v1/posts/{post.Id}/comments", nullCommentContent);
        Assert.Equal(HttpStatusCode.BadRequest, nullCommentResp.StatusCode);
        await AssertProblemDetailsFieldsAsync(nullCommentResp, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
    }

    [Fact]
    public async Task MediaUpload_WhenExceedingMultipartLimitOrMalformed_ShouldReturn413And400ProblemDetails()
    {
        using var factory = new RechLeeWebApplicationFactory();
        using var client = factory.CreateClient();

        await RegisterAndSetBearerAsync(client, "large_media_usr", "large@rechlee.local", "Large Media");

        // > 6 MB avatar multipart exceeds MultipartBodyLengthLimit -> 413 PayloadTooLarge
        var oversizedPng = TestMediaFactory.CreateValidPng((6 * 1024 * 1024) + 2048);
        using (var avatarForm = new MultipartFormDataContent())
        {
            var pngContent = new ByteArrayContent(oversizedPng);
            pngContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            avatarForm.Add(pngContent, "file", "oversized.png");

            var resp413 = await client.PutAsync("/api/v1/users/me/avatar", avatarForm);
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, resp413.StatusCode);
            await AssertProblemDetailsFieldsAsync(resp413, HttpStatusCode.RequestEntityTooLarge, "PAYLOAD_TOO_LARGE");
        }

        // Malformed multipart payload -> 400 BadRequest INVALID_MULTIPART_REQUEST
        using var malformedContent = new StringContent("not-valid-multipart-boundary-body", System.Text.Encoding.UTF8);
        malformedContent.Headers.ContentType = new MediaTypeHeaderValue("multipart/form-data");
        malformedContent.Headers.ContentType.Parameters.Add(new NameValueHeaderValue("boundary", "testboundary"));
        var resp400 = await client.PutAsync("/api/v1/users/me/avatar", malformedContent);
        Assert.Equal(HttpStatusCode.BadRequest, resp400.StatusCode);
        await AssertProblemDetailsFieldsAsync(resp400, HttpStatusCode.BadRequest, "INVALID_MULTIPART_REQUEST");
    }

    [Fact]
    public async Task RateLimiting_WritePolicy_ShouldIsolateByAuthenticatedUserAndReturn429ProblemDetails()
    {
        using var factory = new RechLeeWebApplicationFactory(authPermitLimit: 100, writePermitLimit: 2);
        using var client = factory.CreateClient();

        var userA = await RegisterAndSetBearerAsync(client, "rate_user_a", "ratea@rechlee.local", "Rate A");
        var post = await UploadPhotoPostAsync(client, "Rate limit target"); // write #1 for User A

        var userB = await RegisterAndSetBearerAsync(client, "rate_user_b", "rateb@rechlee.local", "Rate B");

        // Switch back to User A: 2nd write -> 200 OK; 3rd write -> 429 TooManyRequests
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", userA.AccessToken);
        var write2Resp = await client.PostAsync($"/api/v1/posts/{post.Id}/likes", null);
        Assert.Equal(HttpStatusCode.OK, write2Resp.StatusCode);

        var write3Resp = await client.DeleteAsync($"/api/v1/posts/{post.Id}/likes");
        Assert.Equal(HttpStatusCode.TooManyRequests, write3Resp.StatusCode);
        await AssertProblemDetailsFieldsAsync(write3Resp, HttpStatusCode.TooManyRequests, "RATE_LIMIT_EXCEEDED");

        // User B from the same client/IP must NOT have quota consumed by User A -> 200 OK
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", userB.AccessToken);
        var userBWriteResp = await client.PostAsync($"/api/v1/posts/{post.Id}/likes", null);
        Assert.Equal(HttpStatusCode.OK, userBWriteResp.StatusCode);
    }

    [Fact]
    public async Task PostAudio_UploadUrlValidationAnd206RangeStreaming_ShouldWorkEndToEnd()
    {
        using var factory = new RechLeeWebApplicationFactory();
        using var client = factory.CreateClient();

        await RegisterAndSetBearerAsync(client, "audio_creator", "audiocreator@rechlee.local", "Audio Creator");

        // 1. Photo + MP3 AudioFile upload -> 201 + AudioUrl + 206 Range streaming
        var mp3Bytes = TestMediaFactory.CreateValidMp3Id3(64);
        using (var form = new MultipartFormDataContent())
        {
            var photoContent = new ByteArrayContent(TestMediaFactory.CreateValidPng(64));
            photoContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(photoContent, "file", "cover.png");

            var audioContent = new ByteArrayContent(mp3Bytes);
            audioContent.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
            form.Add(audioContent, "audioFile", "track.mp3");
            form.Add(new StringContent("Müzikli fotoğraf"), "caption");

            var resp = await client.PostAsync("/api/v1/posts", form);
            Assert.Equal(HttpStatusCode.Created, resp.StatusCode);

            var created = await resp.Content.ReadFromJsonAsync<PostDto>(_jsonOptions);
            Assert.NotNull(created);
            Assert.NotNull(created.AudioUrl);
            Assert.StartsWith("/api/v1/media/audios/", created.AudioUrl, StringComparison.Ordinal);

            // Fetch post by ID and verify AudioUrl is projected
            var fetched = await client.GetFromJsonAsync<PostDto>($"/api/v1/posts/{created.Id}", _jsonOptions);
            Assert.NotNull(fetched);
            Assert.Equal(created.AudioUrl, fetched.AudioUrl);

            // 206 Range audio streaming + X-Content-Type-Options: nosniff
            using var rangeReq = new HttpRequestMessage(HttpMethod.Get, created.AudioUrl);
            rangeReq.Headers.Range = new RangeHeaderValue(0, 9);
            var rangeResp = await client.SendAsync(rangeReq);

            Assert.Equal(HttpStatusCode.PartialContent, rangeResp.StatusCode);
            Assert.Equal("nosniff", rangeResp.Headers.GetValues("X-Content-Type-Options").Single());
            var slice = await rangeResp.Content.ReadAsByteArrayAsync();
            Assert.Equal(10, slice.Length);
            Assert.Equal(mp3Bytes[..10], slice);
        }

        // 2. Safe local AudioUrl (/audio/track.m4a) -> 201
        using (var localAudioUrlForm = new MultipartFormDataContent())
        {
            var photoContent = new ByteArrayContent(TestMediaFactory.CreateValidJpeg(64));
            photoContent.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            localAudioUrlForm.Add(photoContent, "file", "cover.jpg");
            localAudioUrlForm.Add(new StringContent("/audio/preview-01.m4a"), "audioUrl");

            var resp = await client.PostAsync("/api/v1/posts", localAudioUrlForm);
            Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
            var created = await resp.Content.ReadFromJsonAsync<PostDto>(_jsonOptions);
            Assert.NotNull(created);
            Assert.Equal("/audio/preview-01.m4a", created.AudioUrl);
        }

        // 3. Both AudioFile and AudioUrl provided -> 400
        using (var conflictForm = new MultipartFormDataContent())
        {
            var photoContent = new ByteArrayContent(TestMediaFactory.CreateValidPng(64));
            photoContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            conflictForm.Add(photoContent, "file", "cover.png");

            var audioContent = new ByteArrayContent(TestMediaFactory.CreateValidWav(64));
            audioContent.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
            conflictForm.Add(audioContent, "audioFile", "track.wav");
            conflictForm.Add(new StringContent("https://cdn.example.com/track.wav"), "audioUrl");

            var resp = await client.PostAsync("/api/v1/posts", conflictForm);
            Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        }

        // 4. Dangerous javascript: AudioUrl -> 400
        using (var xssForm = new MultipartFormDataContent())
        {
            var photoContent = new ByteArrayContent(TestMediaFactory.CreateValidPng(64));
            photoContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            xssForm.Add(photoContent, "file", "cover.png");
            xssForm.Add(new StringContent("javascript:alert(1)"), "audioUrl");

            var resp = await client.PostAsync("/api/v1/posts", xssForm);
            Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        }

        // 5. Spoofed .mp3 containing <svg> -> 400
        using (var fakeMp3Form = new MultipartFormDataContent())
        {
            var photoContent = new ByteArrayContent(TestMediaFactory.CreateValidPng(64));
            photoContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            fakeMp3Form.Add(photoContent, "file", "cover.png");

            var fakeAudio = new ByteArrayContent(TestMediaFactory.CreateFakeSvgPayload());
            fakeAudio.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
            fakeMp3Form.Add(fakeAudio, "audioFile", "evil.mp3");

            var resp = await client.PostAsync("/api/v1/posts", fakeMp3Form);
            Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        }

        // 6. AudioFile > 15 MB -> 413 PayloadTooLarge
        var oversizedMp3 = TestMediaFactory.CreateValidMp3Id3((int)MediaConstants.MaxAudioSizeBytes + 1024);
        using (var oversizedForm = new MultipartFormDataContent())
        {
            var photoContent = new ByteArrayContent(TestMediaFactory.CreateValidPng(64));
            photoContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            oversizedForm.Add(photoContent, "file", "cover.png");

            var audioContent = new ByteArrayContent(oversizedMp3);
            audioContent.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
            oversizedForm.Add(audioContent, "audioFile", "huge.mp3");

            var resp413 = await client.PostAsync("/api/v1/posts", oversizedForm);
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, resp413.StatusCode);
            await AssertProblemDetailsFieldsAsync(resp413, HttpStatusCode.RequestEntityTooLarge, "PAYLOAD_TOO_LARGE");
        }
    }

    [Fact]
    public async Task DirectMessaging_SendListReadAndIdor_ShouldWorkEndToEnd()
    {
        using var factory = new RechLeeWebApplicationFactory();
        using var client = factory.CreateClient();

        // 1. Anonymous request -> 401
        var anonResp = await client.GetAsync("/api/v1/messages/conversations");
        Assert.Equal(HttpStatusCode.Unauthorized, anonResp.StatusCode);

        // Register Alice, Bob, Charlie
        var alice = await RegisterAndSetBearerAsync(client, "alice_dm", "alicedm@rechlee.local", "Alice DM");
        var bob = await RegisterAndSetBearerAsync(client, "bob_dm", "bobdm@rechlee.local", "Bob DM");
        var charlie = await RegisterAndSetBearerAsync(client, "charlie_dm", "charliedm@rechlee.local", "Charlie DM");

        // Switch to Alice
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", alice.AccessToken);

        // 2. Self-DM -> 422 SELF_MESSAGE_NOT_ALLOWED
        var selfSendResp = await client.PostAsJsonAsync(
            "/api/v1/messages",
            new SendMessageRequest(alice.User.Id, "Kendime mesaj"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, selfSendResp.StatusCode);
        await AssertProblemDetailsFieldsAsync(selfSendResp, HttpStatusCode.UnprocessableEntity, "SELF_MESSAGE_NOT_ALLOWED");

        var selfWithResp = await client.GetAsync($"/api/v1/messages/with/{alice.User.Id}");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, selfWithResp.StatusCode);

        // Non-existent user -> 404
        var missingUserResp = await client.GetAsync($"/api/v1/messages/with/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missingUserResp.StatusCode);

        // 3. Alice sends 2 messages to Bob -> 201 Created
        var msg1Resp = await client.PostAsJsonAsync("/api/v1/messages", new SendMessageRequest(bob.User.Id, "Selam Bob!"));
        Assert.Equal(HttpStatusCode.Created, msg1Resp.StatusCode);
        var msg1 = await msg1Resp.Content.ReadFromJsonAsync<MessageDto>(_jsonOptions);
        Assert.NotNull(msg1);
        Assert.False(msg1.IsRead);

        await Task.Delay(5);
        var msg2Resp = await client.PostAsJsonAsync("/api/v1/messages", new SendMessageRequest(bob.User.Id, "Nasılsın?"));
        Assert.Equal(HttpStatusCode.Created, msg2Resp.StatusCode);
        var msg2 = await msg2Resp.Content.ReadFromJsonAsync<MessageDto>(_jsonOptions);
        Assert.NotNull(msg2);
        Assert.Equal(msg1.ConversationId, msg2.ConversationId);

        // Switch to Bob: unread-count == 2, conversations shows UnreadCount == 2
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bob.AccessToken);

        var unreadBefore = await client.GetFromJsonAsync<UnreadMessagesCountDto>("/api/v1/messages/unread-count", _jsonOptions);
        Assert.NotNull(unreadBefore);
        Assert.Equal(2, unreadBefore.UnreadCount);

        var bobConversations = await client.GetFromJsonAsync<CursorPagedResponse<ConversationDto>>(
            "/api/v1/messages/conversations",
            _jsonOptions);
        Assert.NotNull(bobConversations);
        var conv = Assert.Single(bobConversations.Items);
        Assert.Equal(alice.User.Id, conv.OtherUser.Id);
        Assert.Equal(2, conv.UnreadCount);
        Assert.Equal("Nasılsın?", conv.LastMessagePreview);

        // Bob reads messages via with/{aliceId} using cursor pagination (limit=1)
        var page1 = await client.GetFromJsonAsync<CursorPagedResponse<MessageDto>>(
            $"/api/v1/messages/with/{alice.User.Id}?limit=1",
            _jsonOptions);
        Assert.NotNull(page1);
        Assert.Single(page1.Items);
        Assert.True(page1.HasMore);
        Assert.NotNull(page1.NextCursor);
        Assert.Equal(msg2.Id, page1.Items[0].Id);

        var page2 = await client.GetFromJsonAsync<CursorPagedResponse<MessageDto>>(
            $"/api/v1/messages/with/{alice.User.Id}?limit=1&cursor={Uri.EscapeDataString(page1.NextCursor)}",
            _jsonOptions);
        Assert.NotNull(page2);
        Assert.Single(page2.Items);
        Assert.False(page2.HasMore);
        Assert.Equal(msg1.Id, page2.Items[0].Id);

        // Bob marks conversation as read -> MarkedCount == 2, unread-count == 0
        var markReadResp = await client.PostAsync($"/api/v1/messages/conversations/{conv.Id}/read", null);
        Assert.Equal(HttpStatusCode.OK, markReadResp.StatusCode);
        var markReadDto = await markReadResp.Content.ReadFromJsonAsync<MarkConversationReadResponseDto>(_jsonOptions);
        Assert.NotNull(markReadDto);
        Assert.Equal(conv.Id, markReadDto.ConversationId);
        Assert.Equal(2, markReadDto.MarkedCount);

        var unreadAfter = await client.GetFromJsonAsync<UnreadMessagesCountDto>("/api/v1/messages/unread-count", _jsonOptions);
        Assert.NotNull(unreadAfter);
        Assert.Equal(0, unreadAfter.UnreadCount);

        // 4. 3rd-party IDOR checks (Charlie) -> 403 Forbidden
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", charlie.AccessToken);

        var charlieReadMsgs = await client.GetAsync($"/api/v1/messages/conversations/{conv.Id}/messages");
        Assert.Equal(HttpStatusCode.Forbidden, charlieReadMsgs.StatusCode);
        await AssertProblemDetailsFieldsAsync(charlieReadMsgs, HttpStatusCode.Forbidden, "FORBIDDEN_ACTION");

        var charlieMarkRead = await client.PostAsync($"/api/v1/messages/conversations/{conv.Id}/read", null);
        Assert.Equal(HttpStatusCode.Forbidden, charlieMarkRead.StatusCode);

        // Non-existent conversation -> 404
        var missingConvResp = await client.GetAsync($"/api/v1/messages/conversations/{Guid.NewGuid()}/messages");
        Assert.Equal(HttpStatusCode.NotFound, missingConvResp.StatusCode);
    }

    private static async Task<AuthResponse> RegisterAndSetBearerAsync(
        HttpClient client,
        string userName,
        string email,
        string displayName)
    {
        var resp = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterRequest(userName, email, displayName, "StrongP@ss1"));

        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        var auth = await resp.Content.ReadFromJsonAsync<AuthResponse>(_jsonOptions);
        Assert.NotNull(auth);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return auth;
    }

    private static async Task<PostDto> UploadPhotoPostAsync(HttpClient client, string caption)
    {
        using var form = new MultipartFormDataContent();
        var pngContent = new ByteArrayContent(TestMediaFactory.CreateValidPng(64));
        pngContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(pngContent, "file", "photo.png");
        form.Add(new StringContent(caption), "caption");

        var resp = await client.PostAsync("/api/v1/posts", form);
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        var post = await resp.Content.ReadFromJsonAsync<PostDto>(_jsonOptions);
        Assert.NotNull(post);
        return post;
    }

    private static async Task AssertProblemDetailsFieldsAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus,
        string expectedErrorCode)
    {
        var body = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;

        Assert.True(root.TryGetProperty("type", out var typeProp) && !string.IsNullOrWhiteSpace(typeProp.GetString()));
        Assert.True(root.TryGetProperty("title", out var titleProp) && !string.IsNullOrWhiteSpace(titleProp.GetString()));
        Assert.True(root.TryGetProperty("status", out var statusProp) && statusProp.GetInt32() == (int)expectedStatus);
        Assert.True(root.TryGetProperty("detail", out var detailProp) && !string.IsNullOrWhiteSpace(detailProp.GetString()));
        Assert.True(root.TryGetProperty("instance", out var instanceProp) && !string.IsNullOrWhiteSpace(instanceProp.GetString()));
        Assert.True(root.TryGetProperty("traceId", out var traceIdProp) && !string.IsNullOrWhiteSpace(traceIdProp.GetString()));
        Assert.True(root.TryGetProperty("errorCode", out var errorCodeProp) && errorCodeProp.GetString() == expectedErrorCode);
    }
}
