using System.Text.RegularExpressions;
using FluentValidation;
using RechLee.Application.Common;
using RechLee.Application.DTOs.Media;
using RechLee.Application.DTOs.Posts;
using RechLee.Domain.Entities;

namespace RechLee.Application.Validators;

/// <summary>
/// Fotoğraf veya Reels videosu gönderi oluşturma isteği doğrulayıcısı.
/// </summary>
public sealed partial class CreatePostRequestValidator : AbstractValidator<CreatePostRequest>
{
    public CreatePostRequestValidator()
    {
        RuleFor(x => x.Caption)
            .Cascade(CascadeMode.Stop)
            .Must(c => c is null || c.Trim().Length <= Post.CaptionMaxLength)
            .WithMessage($"Açıklama en fazla {Post.CaptionMaxLength} karakter olabilir.");

        RuleFor(x => x)
            .Cascade(CascadeMode.Stop)
            .Custom(ValidatePostMediaRules);

        RuleFor(x => x)
            .Cascade(CascadeMode.Stop)
            .Custom(ValidatePostAudioRules);
    }

    private static void ValidatePostMediaRules(
        CreatePostRequest request,
        ValidationContext<CreatePostRequest> context)
    {
        if (request.File is null || request.File.Length <= 0)
        {
            context.AddFailure(nameof(request.File), "Gönderi medya dosyası zorunludur.");
            return;
        }

        var extension = MediaUploadRuleHelper.GetNormalizedExtension(request.File.FileName);
        if (MediaUploadRuleHelper.IsForbiddenSvg(extension, request.File.ContentType))
        {
            context.AddFailure(nameof(request.File), "SVG dosyaları güvenlik nedeniyle yasaktır.");
            return;
        }

        if (MediaConstants.IsVideoExtension(extension))
        {
            ValidateVideoPost(request, context);
            return;
        }

        if (MediaConstants.IsImageExtension(extension))
        {
            ValidatePhotoPost(request, context);
            return;
        }

        context.AddFailure(
            nameof(request.File),
            "Yalnızca .mp4, .webm, .jpg, .jpeg, .png ve .webp dosyaları yüklenebilir.");
    }

    private static void ValidatePostAudioRules(
        CreatePostRequest request,
        ValidationContext<CreatePostRequest> context)
    {
        var hasAudioFile = request.AudioFile is not null;
        var hasAudioUrl = !string.IsNullOrEmpty(request.AudioUrl);

        if (hasAudioFile && hasAudioUrl)
        {
            context.AddFailure(
                nameof(request.AudioUrl),
                "Aynı anda hem ses dosyası hem de ses URL'si gönderilemez.");
            return;
        }

        if (hasAudioFile)
        {
            ValidateAudioUpload(request.AudioFile!, context);
            return;
        }

        if (hasAudioUrl)
        {
            ValidateAudioUrl(request.AudioUrl!, context);
        }
    }

    private static void ValidateAudioUpload(
        MediaUploadInput audioFile,
        ValidationContext<CreatePostRequest> context)
    {
        if (audioFile.Length <= 0)
        {
            context.AddFailure(nameof(CreatePostRequest.AudioFile), "Ses dosyası boş olamaz.");
            return;
        }

        var extension = MediaUploadRuleHelper.GetNormalizedExtension(audioFile.FileName);
        if (MediaUploadRuleHelper.IsForbiddenSvg(extension, audioFile.ContentType))
        {
            context.AddFailure(nameof(CreatePostRequest.AudioFile), "SVG dosyaları güvenlik nedeniyle yasaktır.");
            return;
        }

        if (!MediaConstants.IsAudioExtension(extension))
        {
            context.AddFailure(
                nameof(CreatePostRequest.AudioFile),
                "Yalnızca .mp3, .wav ve .m4a ses formatları desteklenir.");
            return;
        }

        if (!MediaUploadRuleHelper.IsAllowedMimeType(audioFile.ContentType, MediaConstants.AllowedAudioMimeTypes))
        {
            context.AddFailure(
                nameof(CreatePostRequest.AudioFile),
                "Geçersiz ses içerik türü (MIME type).");
        }
    }

    private static void ValidateAudioUrl(
        string audioUrl,
        ValidationContext<CreatePostRequest> context)
    {
        if (audioUrl.Length > Post.AudioUrlMaxLength)
        {
            context.AddFailure(
                nameof(CreatePostRequest.AudioUrl),
                $"Ses URL'si en fazla {Post.AudioUrlMaxLength} karakter olabilir.");
            return;
        }

        if (audioUrl.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
        {
            context.AddFailure(
                nameof(CreatePostRequest.AudioUrl),
                "Ses URL'si boşluk veya kontrol karakteri içeremez.");
            return;
        }

        if (IsSafeLocalAudioPreviewPath(audioUrl) || IsSafeAbsoluteHttpUrl(audioUrl))
        {
            return;
        }

        context.AddFailure(
            nameof(CreatePostRequest.AudioUrl),
            "Ses URL'si yalnızca geçerli bir http/https adresi veya güvenli /audio/<dosya>.(mp3|wav|m4a) yolu olabilir.");
    }

    private static bool IsSafeLocalAudioPreviewPath(string value)
    {
        if (!value.StartsWith("/audio/", StringComparison.Ordinal) ||
            value.Contains("..", StringComparison.Ordinal) ||
            value.Contains("//", StringComparison.Ordinal) ||
            value.Contains('\\'))
        {
            return false;
        }

        return SafeLocalAudioPreviewRegex().IsMatch(value);
    }

    private static bool IsSafeAbsoluteHttpUrl(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(uri.Host))
        {
            return false;
        }

        if (value.Contains("..", StringComparison.OrdinalIgnoreCase) ||
            value.Contains('\\') ||
            value.Contains("%2e", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("javascript:", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("data:", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("vbscript:", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var schemeDelimiterIndex = value.IndexOf("://", StringComparison.Ordinal);
        if (schemeDelimiterIndex < 0)
        {
            return false;
        }

        var afterScheme = value[(schemeDelimiterIndex + 3)..];
        return !afterScheme.Contains("//", StringComparison.Ordinal);
    }

    private static void ValidateVideoPost(
        CreatePostRequest request,
        ValidationContext<CreatePostRequest> context)
    {
        if (!MediaUploadRuleHelper.IsAllowedMimeType(request.File.ContentType, MediaConstants.AllowedVideoMimeTypes))
        {
            context.AddFailure(nameof(request.File), "Geçersiz video içerik türü (MIME type).");
        }

        if (request.File.Length > MediaConstants.MaxVideoSizeBytes)
        {
            context.AddFailure(nameof(request.File), "Reels video boyutu en fazla 50 MB olabilir.");
        }

        if (request.Thumbnail is null)
        {
            context.AddFailure(nameof(request.Thumbnail), "Reels videoları için ilk kare thumbnail görseli zorunludur.");
        }
        else
        {
            MediaUploadRuleHelper.ValidateImageUpload(
                request.Thumbnail,
                context,
                nameof(request.Thumbnail),
                MediaConstants.MaxThumbnailSizeBytes,
                "2 MB");
        }

        if (!request.DurationSeconds.HasValue ||
            request.DurationSeconds.Value <= 0 ||
            request.DurationSeconds.Value > Post.MaxReelsDurationSeconds)
        {
            context.AddFailure(
                nameof(request.DurationSeconds),
                $"Reels video süresi 1 ile {Post.MaxReelsDurationSeconds} saniye arasında olmalıdır.");
        }
    }

    private static void ValidatePhotoPost(
        CreatePostRequest request,
        ValidationContext<CreatePostRequest> context)
    {
        if (!MediaUploadRuleHelper.IsAllowedMimeType(request.File.ContentType, MediaConstants.AllowedImageMimeTypes))
        {
            context.AddFailure(nameof(request.File), "Geçersiz fotoğraf içerik türü (MIME type).");
        }

        if (request.File.Length > MediaConstants.MaxPhotoSizeBytes)
        {
            context.AddFailure(nameof(request.File), "Fotoğraf boyutu en fazla 10 MB olabilir.");
        }

        if (request.DurationSeconds.HasValue)
        {
            context.AddFailure(nameof(request.DurationSeconds), "Fotoğraf gönderilerinde video süresi belirtilemez.");
        }

        if (request.Thumbnail is not null)
        {
            MediaUploadRuleHelper.ValidateImageUpload(
                request.Thumbnail,
                context,
                nameof(request.Thumbnail),
                MediaConstants.MaxThumbnailSizeBytes,
                "2 MB");
        }
    }

    [GeneratedRegex("^/audio/[a-zA-Z0-9._-]+\\.(mp3|wav|m4a)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SafeLocalAudioPreviewRegex();
}
