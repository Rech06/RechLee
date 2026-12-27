using System.Text.RegularExpressions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RechLee.Application.Abstractions.Media;
using RechLee.Application.Common;
using RechLee.Application.DTOs.Media;
using RechLee.Infrastructure.Options;

namespace RechLee.Infrastructure.Media;

/// <summary>
/// Magic-byte imza kontrolü, SVG engellemesi ve path traversal koruması ile güvenli yerel medya depolama sağlar.
/// </summary>
public sealed partial class MagicByteMediaStorageService : IMediaStorageService
{
    private static readonly HashSet<string> _allowedBuckets = new(StringComparer.Ordinal)
    {
        MediaConstants.VideosBucket,
        MediaConstants.PhotosBucket,
        MediaConstants.ThumbnailsBucket,
        MediaConstants.AvatarsBucket,
        MediaConstants.AudiosBucket
    };

    private readonly string _rootDirectory;
    private readonly MediaStorageOptions _options;
    private readonly ILogger<MagicByteMediaStorageService> _logger;

    public MagicByteMediaStorageService(
        IOptions<MediaStorageOptions> options,
        IHostEnvironment hostEnvironment,
        ILogger<MagicByteMediaStorageService> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(hostEnvironment);
        ArgumentNullException.ThrowIfNull(logger);

        _options = options.Value;
        _logger = logger;

        _rootDirectory = string.IsNullOrWhiteSpace(_options.RootPath)
            ? Path.GetFullPath(Path.Combine(hostEnvironment.ContentRootPath, "App_Data", "media"))
            : Path.GetFullPath(_options.RootPath);
    }

    public async Task<StoredMediaResult> SavePostMediaAsync(
        MediaUploadInput file,
        CancellationToken cancellationToken = default)
    {
        var target = MediaValidationHelper.ResolvePostTarget(file, _options);
        var urlPath = await SaveValidatedFileAsync(file, target, cancellationToken);
        return new StoredMediaResult(urlPath, target.PostMediaType!.Value);
    }

    public Task<string> SaveThumbnailAsync(
        MediaUploadInput file,
        CancellationToken cancellationToken = default)
        => SaveValidatedFileAsync(file, MediaValidationHelper.ResolveThumbnailTarget(file, _options), cancellationToken);

    public Task<string> SaveAvatarAsync(
        MediaUploadInput file,
        CancellationToken cancellationToken = default)
        => SaveValidatedFileAsync(file, MediaValidationHelper.ResolveAvatarTarget(file, _options), cancellationToken);

    public Task<string> SaveAudioAsync(
        MediaUploadInput file,
        CancellationToken cancellationToken = default)
        => SaveValidatedFileAsync(file, MediaValidationHelper.ResolveAudioTarget(file, _options), cancellationToken);

    public MediaFileDescriptor? GetMediaFile(string bucket, string fileName)
    {
        if (string.IsNullOrWhiteSpace(bucket) || string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }

        var normalizedBucket = bucket.Trim().ToLowerInvariant();
        if (!_allowedBuckets.Contains(normalizedBucket))
        {
            return null;
        }

        var safeFileName = Path.GetFileName(fileName.Trim());
        if (!string.Equals(safeFileName, fileName.Trim(), StringComparison.Ordinal) ||
            !SafeMediaFileNameRegex().IsMatch(safeFileName))
        {
            return null;
        }

        var bucketDirectory = Path.GetFullPath(Path.Combine(_rootDirectory, normalizedBucket));
        var fullPath = Path.GetFullPath(Path.Combine(bucketDirectory, safeFileName));
        var bucketPrefix = bucketDirectory.EndsWith(Path.DirectorySeparatorChar)
            ? bucketDirectory
            : bucketDirectory + Path.DirectorySeparatorChar;

        if (!fullPath.StartsWith(bucketPrefix, StringComparison.OrdinalIgnoreCase) || !File.Exists(fullPath))
        {
            return null;
        }

        var extension = Path.GetExtension(safeFileName).ToLowerInvariant();
        if (!MediaValidationHelper.TryGetMimeType(extension, out var contentType))
        {
            return null;
        }

        return new MediaFileDescriptor(fullPath, contentType, safeFileName);
    }

    public void TryDeleteMedia(string? urlPath)
    {
        if (string.IsNullOrWhiteSpace(urlPath))
        {
            return;
        }

        var match = MediaUrlPathRegex().Match(urlPath.Trim());
        if (!match.Success)
        {
            return;
        }

        var descriptor = GetMediaFile(match.Groups[1].Value, match.Groups[2].Value);
        if (descriptor is null)
        {
            return;
        }

        try
        {
            File.Delete(descriptor.PhysicalPath);
        }
        catch (IOException ex)
        {
            _logger.LogWarning(ex, "Medya dosyası silinemedi: {FileName}", descriptor.DownloadName);
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning(ex, "Medya dosyası silme yetki hatası: {FileName}", descriptor.DownloadName);
        }
    }

    private async Task<string> SaveValidatedFileAsync(
        MediaUploadInput file,
        MediaUploadTarget target,
        CancellationToken cancellationToken)
    {
        var (headerBuffer, headerLength) = await MediaValidationHelper.ValidateAndReadHeaderAsync(
            file,
            target.MaxSizeBytes,
            target.Kind,
            target.Extension,
            cancellationToken);

        var bucketDirectory = Path.GetFullPath(Path.Combine(_rootDirectory, target.Bucket));
        Directory.CreateDirectory(bucketDirectory);

        var fileName = $"{Guid.NewGuid():N}{target.Extension}";
        var physicalPath = Path.GetFullPath(Path.Combine(bucketDirectory, fileName));

        var writeSucceeded = false;
        try
        {
            await using var outputStream = new FileStream(
                physicalPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                MediaValidationHelper.CopyBufferSize,
                useAsync: true);

            await MediaValidationHelper.CopyValidatedToStreamAsync(
                file.Content,
                headerBuffer,
                headerLength,
                outputStream,
                target.MaxSizeBytes,
                cancellationToken);

            writeSucceeded = true;
        }
        finally
        {
            if (!writeSucceeded && File.Exists(physicalPath))
            {
                try
                {
                    File.Delete(physicalPath);
                }
                catch (IOException ex)
                {
                    _logger.LogWarning(ex, "Başarısız yükleme sonrası geçici dosya temizlenemedi: {FileName}", fileName);
                }
            }
        }

        return $"/api/v1/media/{target.Bucket}/{fileName}";
    }

    [GeneratedRegex("^[a-fA-F0-9]{32}\\.(mp4|webm|jpg|jpeg|png|webp|mp3|wav|m4a)$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeMediaFileNameRegex();

    [GeneratedRegex("^/api/v1/media/(videos|photos|thumbnails|avatars|audios)/([a-fA-F0-9]{32}\\.(mp4|webm|jpg|jpeg|png|webp|mp3|wav|m4a))$", RegexOptions.CultureInvariant)]
    private static partial Regex MediaUrlPathRegex();
}
