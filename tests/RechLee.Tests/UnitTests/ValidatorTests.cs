using System.Text;
using FluentValidation.TestHelper;
using RechLee.Application.Common;
using RechLee.Application.DTOs.Auth;
using RechLee.Application.DTOs.Comments;
using RechLee.Application.DTOs.Media;
using RechLee.Application.DTOs.Messages;
using RechLee.Application.DTOs.Posts;
using RechLee.Application.DTOs.Users;
using RechLee.Application.Validators;
using RechLee.Domain.Entities;

namespace RechLee.Tests.UnitTests;

/// <summary>
/// Tüm Request DTO FluentValidation doğrulayıcılarını test eder.
/// </summary>
public sealed class ValidatorTests
{
    [Fact]
    public void RegisterRequestValidator_WhenValid_ShouldPass()
    {
        var validator = new RegisterRequestValidator();
        var request = new RegisterRequest("alice_dev", "alice@rechlee.local", "Alice Dev", "StrongP@ss1");

        var result = validator.TestValidate(request);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("me")]
    [InlineData("search")]
    [InlineData("bad user!")]
    public void RegisterRequestValidator_WhenUserNameInvalidOrReserved_ShouldFail(string userName)
    {
        var validator = new RegisterRequestValidator();
        var request = new RegisterRequest(userName, "alice@rechlee.local", "Alice", "StrongP@ss1");

        var result = validator.TestValidate(request);

        result.ShouldHaveValidationErrorFor(x => x.UserName);
    }

    [Theory]
    [InlineData("short1!")]
    [InlineData("alllowercase1!")]
    [InlineData("ALLUPPERCASE1!")]
    [InlineData("NoDigitsHere!")]
    [InlineData("NoSpecialChar1")]
    public void RegisterRequestValidator_WhenPasswordWeak_ShouldFail(string password)
    {
        var validator = new RegisterRequestValidator();
        var request = new RegisterRequest("valid_user", "valid@rechlee.local", "Valid", password);

        var result = validator.TestValidate(request);

        result.ShouldHaveValidationErrorFor(x => x.Password);
    }

    [Fact]
    public void LoginRefreshLogoutValidators_WhenEmptyOrValid_ShouldEnforceRequiredFields()
    {
        var loginValidator = new LoginRequestValidator();
        var refreshValidator = new RefreshTokenRequestValidator();
        var logoutValidator = new LogoutRequestValidator();

        var invalidLoginResult = loginValidator.TestValidate(new LoginRequest("", ""));
        invalidLoginResult.ShouldHaveValidationErrorFor(x => x.EmailOrUserName);
        invalidLoginResult.ShouldHaveValidationErrorFor(x => x.Password);
        loginValidator.TestValidate(new LoginRequest("alice", "Pass123!")).ShouldNotHaveAnyValidationErrors();

        refreshValidator.TestValidate(new RefreshTokenRequest("   ")).ShouldHaveValidationErrorFor(x => x.RefreshToken);
        refreshValidator.TestValidate(new RefreshTokenRequest("valid-token")).ShouldNotHaveAnyValidationErrors();

        logoutValidator.TestValidate(new LogoutRequest("")).ShouldHaveValidationErrorFor(x => x.RefreshToken);
        logoutValidator.TestValidate(new LogoutRequest("valid-token")).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void CreatePostRequestValidator_WhenPhotoIsValid_ShouldPass()
    {
        var validator = new CreatePostRequestValidator();
        using var stream = new MemoryStream([0xFF, 0xD8, 0xFF, 0xE0]);
        var request = new CreatePostRequest(
            new MediaUploadInput(stream, "photo.jpg", "image/jpeg", stream.Length),
            Thumbnail: null,
            Caption: "Güzel bir kare",
            DurationSeconds: null);

        var result = validator.TestValidate(request);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void CreatePostRequestValidator_WhenReelsVideoMissingThumbnailOrInvalidDuration_ShouldFail()
    {
        var validator = new CreatePostRequestValidator();
        using var stream = new MemoryStream([0, 0, 0, 24, (byte)'f', (byte)'t', (byte)'y', (byte)'p']);

        var missingThumbRequest = new CreatePostRequest(
            new MediaUploadInput(stream, "reel.mp4", "video/mp4", 1024),
            Thumbnail: null,
            Caption: "Reels",
            DurationSeconds: 15);

        validator.TestValidate(missingThumbRequest).ShouldHaveValidationErrorFor(x => x.Thumbnail);

        using var thumbStream = new MemoryStream([0x89, 0x50, 0x4E, 0x47]);
        var invalidDurationRequest = new CreatePostRequest(
            new MediaUploadInput(stream, "reel.mp4", "video/mp4", 1024),
            new MediaUploadInput(thumbStream, "thumb.png", "image/png", 100),
            Caption: "Reels",
            DurationSeconds: Post.MaxReelsDurationSeconds + 1);

        validator.TestValidate(invalidDurationRequest).ShouldHaveValidationErrorFor(x => x.DurationSeconds);
    }

    [Fact]
    public void CreatePostRequestValidator_WhenSvgOrOversizedOrPhotoWithDuration_ShouldFail()
    {
        var validator = new CreatePostRequestValidator();
        using var svgStream = new MemoryStream(Encoding.UTF8.GetBytes("<svg></svg>"));

        var svgRequest = new CreatePostRequest(
            new MediaUploadInput(svgStream, "xss.svg", "image/svg+xml", svgStream.Length),
            null,
            null,
            null);

        validator.TestValidate(svgRequest).ShouldHaveValidationErrorFor(x => x.File);

        using var photoStream = new MemoryStream([1, 2, 3]);
        var oversizedPhoto = new CreatePostRequest(
            new MediaUploadInput(photoStream, "huge.jpg", "image/jpeg", MediaConstants.MaxPhotoSizeBytes + 1),
            null,
            null,
            DurationSeconds: 10);

        var photoResult = validator.TestValidate(oversizedPhoto);
        photoResult.ShouldHaveValidationErrorFor(x => x.File);
        photoResult.ShouldHaveValidationErrorFor(x => x.DurationSeconds);
    }

    [Fact]
    public void CreateCommentRequestValidator_ShouldValidateContentAndParentId()
    {
        var validator = new CreateCommentRequestValidator();

        validator.TestValidate(new CreateCommentRequest("   ")).ShouldHaveValidationErrorFor(x => x.Content);
        validator.TestValidate(new CreateCommentRequest(new string('a', Comment.ContentMaxLength + 1)))
            .ShouldHaveValidationErrorFor(x => x.Content);
        validator.TestValidate(new CreateCommentRequest("Güzel yorum", Guid.Empty))
            .ShouldHaveValidationErrorFor(x => x.ParentCommentId);
        validator.TestValidate(new CreateCommentRequest("Harika!", Guid.NewGuid()))
            .ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void UpdateProfileAndAvatarValidators_ShouldValidateFieldsAndImageLimits()
    {
        var profileValidator = new UpdateProfileRequestValidator();
        var avatarValidator = new UpdateAvatarRequestValidator();

        profileValidator.TestValidate(new UpdateProfileRequest("me", "Name", null))
            .ShouldHaveValidationErrorFor(x => x.UserName);
        profileValidator.TestValidate(new UpdateProfileRequest("valid_name", "Display", new string('b', UserProfile.BioMaxLength + 1)))
            .ShouldHaveValidationErrorFor(x => x.Bio);
        profileValidator.TestValidate(new UpdateProfileRequest("valid_name", "Display", "Bio"))
            .ShouldNotHaveAnyValidationErrors();

        using var stream = new MemoryStream([1, 2, 3]);
        avatarValidator.TestValidate(new UpdateAvatarRequest(new MediaUploadInput(stream, "avatar.svg", "image/svg+xml", 10)))
            .ShouldHaveValidationErrorFor(x => x.File);
        avatarValidator.TestValidate(new UpdateAvatarRequest(new MediaUploadInput(stream, "avatar.png", "image/png", MediaConstants.MaxAvatarSizeBytes + 1)))
            .ShouldHaveValidationErrorFor(x => x.File);
        avatarValidator.TestValidate(new UpdateAvatarRequest(new MediaUploadInput(stream, "avatar.webp", "image/webp", 512)))
            .ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void AllValidators_WhenStringOrFileFieldsAreNull_ShouldFailValidationWithoutNullReferenceException()
    {
        var registerResult = new RegisterRequestValidator().TestValidate(new RegisterRequest(null!, null!, null!, null!));
        registerResult.ShouldHaveValidationErrorFor(x => x.UserName);
        registerResult.ShouldHaveValidationErrorFor(x => x.Email);
        registerResult.ShouldHaveValidationErrorFor(x => x.DisplayName);
        registerResult.ShouldHaveValidationErrorFor(x => x.Password);

        var loginResult = new LoginRequestValidator().TestValidate(new LoginRequest(null!, null!));
        loginResult.ShouldHaveValidationErrorFor(x => x.EmailOrUserName);
        loginResult.ShouldHaveValidationErrorFor(x => x.Password);

        new RefreshTokenRequestValidator().TestValidate(new RefreshTokenRequest(null!))
            .ShouldHaveValidationErrorFor(x => x.RefreshToken);

        new LogoutRequestValidator().TestValidate(new LogoutRequest(null!))
            .ShouldHaveValidationErrorFor(x => x.RefreshToken);

        new CreateCommentRequestValidator().TestValidate(new CreateCommentRequest(null!))
            .ShouldHaveValidationErrorFor(x => x.Content);

        var profileResult = new UpdateProfileRequestValidator().TestValidate(new UpdateProfileRequest(null!, null!, null));
        profileResult.ShouldHaveValidationErrorFor(x => x.UserName);
        profileResult.ShouldHaveValidationErrorFor(x => x.DisplayName);

        new CreatePostRequestValidator().TestValidate(new CreatePostRequest(null!, null, null, null))
            .ShouldHaveValidationErrorFor(x => x.File);

        new UpdateAvatarRequestValidator().TestValidate(new UpdateAvatarRequest(null!))
            .ShouldHaveValidationErrorFor(x => x.File);

        var sendMsgNullResult = new SendMessageRequestValidator().TestValidate(new SendMessageRequest(Guid.Empty, null!));
        sendMsgNullResult.ShouldHaveValidationErrorFor(x => x.RecipientId);
        sendMsgNullResult.ShouldHaveValidationErrorFor(x => x.Content);
    }

    [Fact]
    public void CreatePostRequestValidator_WhenAudioFileAndAudioUrlBothProvided_ShouldFail()
    {
        var validator = new CreatePostRequestValidator();
        using var photoStream = new MemoryStream([0xFF, 0xD8, 0xFF, 0xE0]);
        using var audioStream = new MemoryStream([(byte)'I', (byte)'D', (byte)'3', 0x03]);

        var request = new CreatePostRequest(
            new MediaUploadInput(photoStream, "photo.jpg", "image/jpeg", photoStream.Length),
            Thumbnail: null,
            Caption: null,
            DurationSeconds: null,
            AudioFile: new MediaUploadInput(audioStream, "song.mp3", "audio/mpeg", audioStream.Length),
            AudioUrl: "https://cdn.example.com/song.mp3");

        var result = validator.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.AudioUrl);
    }

    [Theory]
    [InlineData("https://cdn.example.com/tracks/sample.mp3")]
    [InlineData("http://localhost:3000/audio/preview.wav")]
    [InlineData("/audio/sample_01.mp3")]
    [InlineData("/audio/track-2.wav")]
    [InlineData("/audio/voice.note.m4a")]
    public void CreatePostRequestValidator_WhenAudioUrlIsSafe_ShouldPass(string audioUrl)
    {
        var validator = new CreatePostRequestValidator();
        using var photoStream = new MemoryStream([0xFF, 0xD8, 0xFF, 0xE0]);
        var request = new CreatePostRequest(
            new MediaUploadInput(photoStream, "photo.jpg", "image/jpeg", photoStream.Length),
            Thumbnail: null,
            Caption: null,
            DurationSeconds: null,
            AudioFile: null,
            AudioUrl: audioUrl);

        validator.TestValidate(request).ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:audio/mpeg;base64,SUQz")]
    [InlineData("file:///etc/passwd")]
    [InlineData("https://cdn.example.com/tracks/../secret.mp3")]
    [InlineData("https://cdn.example.com/tracks//song.mp3")]
    [InlineData("https://cdn.example.com/tracks\\song.mp3")]
    [InlineData("https://cdn.example.com/%2e%2e/secret.mp3")]
    [InlineData("https://cdn.example.com/tracks/%2E/song.mp3")]
    [InlineData("https://cdn.example.com/song.mp3?next=javascript:alert(1)")]
    [InlineData("https://cdn.example.com/song.mp3?src=data:text/html,xss")]
    [InlineData("https://cdn.example.com/song.mp3?x=vbscript:msgbox(1)")]
    [InlineData("/audio/../secret.mp3")]
    [InlineData("/audio//double.mp3")]
    [InlineData("/audio/sub\\track.mp3")]
    [InlineData("/audio/..mp3")]
    [InlineData("/audio/wrong.ogg")]
    [InlineData("https://cdn.example.com/has space.mp3")]
    [InlineData("   ")]
    public void CreatePostRequestValidator_WhenAudioUrlIsUnsafeOrInvalid_ShouldFail(string unsafeAudioUrl)
    {
        var validator = new CreatePostRequestValidator();
        using var photoStream = new MemoryStream([0xFF, 0xD8, 0xFF, 0xE0]);
        var request = new CreatePostRequest(
            new MediaUploadInput(photoStream, "photo.jpg", "image/jpeg", photoStream.Length),
            Thumbnail: null,
            Caption: null,
            DurationSeconds: null,
            AudioFile: null,
            AudioUrl: unsafeAudioUrl);

        validator.TestValidate(request).ShouldHaveValidationErrorFor(x => x.AudioUrl);
    }

    [Fact]
    public void CreatePostRequestValidator_WhenAudioFileValidOversizedOrInvalid_ShouldBehaveAsDesigned()
    {
        var validator = new CreatePostRequestValidator();
        using var photoStream = new MemoryStream([0xFF, 0xD8, 0xFF, 0xE0]);
        using var audioStream = new MemoryStream([(byte)'I', (byte)'D', (byte)'3', 0x03]);

        // Valid .mp3 and > 15 MB length passes validator so storage returns 413 PayloadTooLarge
        var oversizedAudioRequest = new CreatePostRequest(
            new MediaUploadInput(photoStream, "photo.jpg", "image/jpeg", photoStream.Length),
            null,
            null,
            null,
            AudioFile: new MediaUploadInput(audioStream, "big.mp3", "audio/mpeg", MediaConstants.MaxAudioSizeBytes + 1));
        validator.TestValidate(oversizedAudioRequest).ShouldNotHaveAnyValidationErrors();

        // SVG or invalid MIME fails validator with 400
        var svgAudioRequest = new CreatePostRequest(
            new MediaUploadInput(photoStream, "photo.jpg", "image/jpeg", photoStream.Length),
            null,
            null,
            null,
            AudioFile: new MediaUploadInput(audioStream, "xss.svg", "image/svg+xml", 128));
        validator.TestValidate(svgAudioRequest).ShouldHaveValidationErrorFor(x => x.AudioFile);

        var badMimeAudioRequest = new CreatePostRequest(
            new MediaUploadInput(photoStream, "photo.jpg", "image/jpeg", photoStream.Length),
            null,
            null,
            null,
            AudioFile: new MediaUploadInput(audioStream, "track.mp3", "text/plain", 128));
        validator.TestValidate(badMimeAudioRequest).ShouldHaveValidationErrorFor(x => x.AudioFile);
    }

    [Fact]
    public void SendMessageRequestValidator_ShouldValidateRecipientAndContent()
    {
        var validator = new SendMessageRequestValidator();

        validator.TestValidate(new SendMessageRequest(Guid.Empty, "Merhaba"))
            .ShouldHaveValidationErrorFor(x => x.RecipientId);
        validator.TestValidate(new SendMessageRequest(Guid.NewGuid(), "   "))
            .ShouldHaveValidationErrorFor(x => x.Content);
        validator.TestValidate(new SendMessageRequest(Guid.NewGuid(), new string('x', Message.ContentMaxLength + 1)))
            .ShouldHaveValidationErrorFor(x => x.Content);
        validator.TestValidate(new SendMessageRequest(Guid.NewGuid(), "Selam!"))
            .ShouldNotHaveAnyValidationErrors();
    }
}
