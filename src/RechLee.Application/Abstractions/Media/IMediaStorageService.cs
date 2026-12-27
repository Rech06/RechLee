using RechLee.Application.DTOs.Media;

namespace RechLee.Application.Abstractions.Media;

/// <summary>
/// Magic-byte doğrulamalı güvenli medya depolama ve sunum sözleşmesi.
/// </summary>
public interface IMediaStorageService
{
    Task<StoredMediaResult> SavePostMediaAsync(
        MediaUploadInput file,
        CancellationToken cancellationToken = default);

    Task<string> SaveThumbnailAsync(
        MediaUploadInput file,
        CancellationToken cancellationToken = default);

    Task<string> SaveAvatarAsync(
        MediaUploadInput file,
        CancellationToken cancellationToken = default);

    Task<string> SaveAudioAsync(
        MediaUploadInput file,
        CancellationToken cancellationToken = default);

    MediaFileDescriptor? GetMediaFile(string bucket, string fileName);

    void TryDeleteMedia(string? urlPath);
}
