using FluentValidation;
using RechLee.Application.Common;
using RechLee.Application.DTOs.Media;

namespace RechLee.Application.Validators;

internal static class MediaUploadRuleHelper
{
    public static void ValidateImageUpload<T>(
        MediaUploadInput? file,
        ValidationContext<T> context,
        string propertyName,
        long maxSizeBytes,
        string sizeLabel)
    {
        if (file is null)
        {
            context.AddFailure(propertyName, "Görsel dosyası zorunludur.");
            return;
        }

        if (file.Length <= 0)
        {
            context.AddFailure(propertyName, "Yüklenen dosya boş olamaz.");
            return;
        }

        var extension = GetNormalizedExtension(file.FileName);
        if (IsForbiddenSvg(extension, file.ContentType))
        {
            context.AddFailure(propertyName, "SVG dosyaları güvenlik nedeniyle yasaktır.");
            return;
        }

        if (!MediaConstants.IsImageExtension(extension))
        {
            context.AddFailure(propertyName, "Yalnızca .jpg, .jpeg, .png ve .webp görsel formatları desteklenir.");
            return;
        }

        if (!IsAllowedMimeType(file.ContentType, MediaConstants.AllowedImageMimeTypes))
        {
            context.AddFailure(propertyName, "Geçersiz görsel içerik türü (MIME type).");
            return;
        }

        if (file.Length > maxSizeBytes)
        {
            context.AddFailure(propertyName, $"Görsel boyutu en fazla {sizeLabel} olabilir.");
        }
    }

    public static string GetNormalizedExtension(string? fileName)
    {
        return string.IsNullOrWhiteSpace(fileName)
            ? string.Empty
            : Path.GetExtension(fileName.Trim()).ToLowerInvariant();
    }

    public static bool IsForbiddenSvg(string extension, string? contentType)
    {
        if (string.Equals(extension, ".svg", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(extension, ".svgz", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(contentType) &&
               contentType.Contains("svg", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsAllowedMimeType(string? contentType, IReadOnlyList<string> allowedMimeTypes)
    {
        if (string.IsNullOrWhiteSpace(contentType))
        {
            return false;
        }

        var normalized = contentType.Split(';', 2)[0].Trim();
        return allowedMimeTypes.Contains(normalized, StringComparer.OrdinalIgnoreCase);
    }
}
