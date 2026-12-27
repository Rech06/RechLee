using RechLee.Application.Common;

namespace RechLee.Infrastructure.Options;

/// <summary>
/// Yerel medya depolama kök dizini ve dosya boyutu sınırlarını yapılandırır.
/// </summary>
public sealed class MediaStorageOptions
{
    public const string SectionName = "MediaStorage";

    public string RootPath { get; init; } = string.Empty;

    public long MaxPhotoSizeBytes { get; init; } = MediaConstants.MaxPhotoSizeBytes;

    public long MaxVideoSizeBytes { get; init; } = MediaConstants.MaxVideoSizeBytes;

    public long MaxThumbnailSizeBytes { get; init; } = MediaConstants.MaxThumbnailSizeBytes;

    public long MaxAvatarSizeBytes { get; init; } = MediaConstants.MaxAvatarSizeBytes;

    public long MaxAudioSizeBytes { get; init; } = MediaConstants.MaxAudioSizeBytes;
}
