using FluentValidation;
using RechLee.Application.Common;
using RechLee.Application.DTOs.Posts;
using RechLee.Domain.Entities;

namespace RechLee.Application.Validators;

/// <summary>
/// Fotoğraf veya Reels videosu gönderi oluşturma isteği doğrulayıcısı.
/// </summary>
public sealed class CreatePostRequestValidator : AbstractValidator<CreatePostRequest>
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
}
