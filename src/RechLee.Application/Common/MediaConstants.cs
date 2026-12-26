namespace RechLee.Application.Common;

/// <summary>
/// Medya yükleme ve doğrulama işlemlerinde kullanılan merkezi boyut ve format sabitleri.
/// </summary>
public static class MediaConstants
{
    public const long MaxPhotoSizeBytes = 10L * 1024 * 1024;
    public const long MaxVideoSizeBytes = 50L * 1024 * 1024;
    public const long MaxThumbnailSizeBytes = 2L * 1024 * 1024;
    public const long MaxAvatarSizeBytes = 5L * 1024 * 1024;

    public const string VideosBucket = "videos";
    public const string PhotosBucket = "photos";
    public const string ThumbnailsBucket = "thumbnails";
    public const string AvatarsBucket = "avatars";

    public static readonly IReadOnlyList<string> AllowedImageExtensions =
    [
        ".jpg",
        ".jpeg",
        ".png",
        ".webp"
    ];

    public static readonly IReadOnlyList<string> AllowedVideoExtensions =
    [
        ".mp4",
        ".webm"
    ];

    public static readonly IReadOnlyList<string> AllowedImageMimeTypes =
    [
        "image/jpeg",
        "image/png",
        "image/webp"
    ];

    public static readonly IReadOnlyList<string> AllowedVideoMimeTypes =
    [
        "video/mp4",
        "video/webm"
    ];

    public static bool IsImageExtension(string? extension)
    {
        return !string.IsNullOrWhiteSpace(extension) &&
               AllowedImageExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
    }

    public static bool IsVideoExtension(string? extension)
    {
        return !string.IsNullOrWhiteSpace(extension) &&
               AllowedVideoExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
    }
}
