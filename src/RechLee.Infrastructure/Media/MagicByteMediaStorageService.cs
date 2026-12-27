using System.Text;
using System.Text.RegularExpressions;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RechLee.Application.Abstractions.Media;
using RechLee.Application.Common;
using RechLee.Application.Common.Exceptions;
using RechLee.Application.DTOs.Media;
using RechLee.Domain.Enums;
using RechLee.Infrastructure.Options;

namespace RechLee.Infrastructure.Media;

/// <summary>
/// Magic-byte imza kontrolü, SVG engellemesi ve path traversal koruması ile güvenli yerel medya depolama sağlar.
/// </summary>
public sealed partial class MagicByteMediaStorageService : IMediaStorageService
{
    private const int HeaderProbeLength = 512;
    private const int CopyBufferSize = 81920;

    private enum MediaKind
    {
        Image,
        Video,
        Audio
    }

    private static readonly IReadOnlyDictionary<string, string> _mimeTypesByExtension =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".png"] = "image/png",
            [".webp"] = "image/webp",
            [".mp4"] = "video/mp4",
            [".webm"] = "video/webm",
            [".mp3"] = "audio/mpeg",
            [".wav"] = "audio/wav",
            [".m4a"] = "audio/mp4"
        };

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
        ArgumentNullException.ThrowIfNull(file);

        var extension = GetValidatedExtension(file);
        if (MediaConstants.IsVideoExtension(extension))
        {
            var maxVideoSize = _options.MaxVideoSizeBytes > 0
                ? _options.MaxVideoSizeBytes
                : MediaConstants.MaxVideoSizeBytes;

            var urlPath = await SaveValidatedFileAsync(
                file,
                MediaConstants.VideosBucket,
                extension,
                maxVideoSize,
                MediaKind.Video,
                cancellationToken);

            return new StoredMediaResult(urlPath, MediaType.ReelsVideo);
        }

        if (MediaConstants.IsImageExtension(extension))
        {
            var maxPhotoSize = _options.MaxPhotoSizeBytes > 0
                ? _options.MaxPhotoSizeBytes
                : MediaConstants.MaxPhotoSizeBytes;

            var urlPath = await SaveValidatedFileAsync(
                file,
                MediaConstants.PhotosBucket,
                extension,
                maxPhotoSize,
                MediaKind.Image,
                cancellationToken);

            return new StoredMediaResult(urlPath, MediaType.Photo);
        }

        throw CreateValidationError("Desteklenmeyen medya uzantısı.");
    }

    public async Task<string> SaveThumbnailAsync(
        MediaUploadInput file,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        var extension = GetValidatedExtension(file);
        if (!MediaConstants.IsImageExtension(extension))
        {
            throw CreateValidationError("Thumbnail yalnızca .jpg, .jpeg, .png veya .webp olabilir.");
        }

        var maxThumbnailSize = _options.MaxThumbnailSizeBytes > 0
            ? _options.MaxThumbnailSizeBytes
            : MediaConstants.MaxThumbnailSizeBytes;

        return await SaveValidatedFileAsync(
            file,
            MediaConstants.ThumbnailsBucket,
            extension,
            maxThumbnailSize,
            MediaKind.Image,
            cancellationToken);
    }

    public async Task<string> SaveAvatarAsync(
        MediaUploadInput file,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        var extension = GetValidatedExtension(file);
        if (!MediaConstants.IsImageExtension(extension))
        {
            throw CreateValidationError("Avatar yalnızca .jpg, .jpeg, .png veya .webp olabilir.");
        }

        var maxAvatarSize = _options.MaxAvatarSizeBytes > 0
            ? _options.MaxAvatarSizeBytes
            : MediaConstants.MaxAvatarSizeBytes;

        return await SaveValidatedFileAsync(
            file,
            MediaConstants.AvatarsBucket,
            extension,
            maxAvatarSize,
            MediaKind.Image,
            cancellationToken);
    }

    public async Task<string> SaveAudioAsync(
        MediaUploadInput file,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        var extension = GetValidatedExtension(file);
        if (!MediaConstants.IsAudioExtension(extension))
        {
            throw CreateValidationError("Ses dosyası yalnızca .mp3, .wav veya .m4a olabilir.");
        }

        var maxAudioSize = _options.MaxAudioSizeBytes > 0
            ? _options.MaxAudioSizeBytes
            : MediaConstants.MaxAudioSizeBytes;

        return await SaveValidatedFileAsync(
            file,
            MediaConstants.AudiosBucket,
            extension,
            maxAudioSize,
            MediaKind.Audio,
            cancellationToken);
    }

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
        if (!_mimeTypesByExtension.TryGetValue(extension, out var contentType))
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
        string bucket,
        string extension,
        long maxSizeBytes,
        MediaKind mediaKind,
        CancellationToken cancellationToken)
    {
        if (file.Length <= 0)
        {
            throw CreateValidationError("Yüklenen dosya boş olamaz.");
        }

        if (file.Length > maxSizeBytes)
        {
            throw new PayloadTooLargeException(
                $"Dosya boyutu izin verilen sınırı ({maxSizeBytes / (1024 * 1024)} MB) aşıyor.",
                "PAYLOAD_TOO_LARGE");
        }

        ValidateDeclaredMimeType(file.ContentType, mediaKind);

        if (file.Content.CanSeek)
        {
            file.Content.Position = 0;
        }

        var headerBuffer = new byte[HeaderProbeLength];
        var headerLength = await ReadHeaderBytesAsync(file.Content, headerBuffer, cancellationToken);
        if (headerLength <= 0)
        {
            throw CreateValidationError("Yüklenen dosya içeriği okunamadı veya boş.");
        }

        var headerSpan = headerBuffer.AsSpan(0, headerLength);
        EnsureNotSvgOrXmlPayload(headerSpan);
        EnsureMagicBytesMatchExtension(headerSpan, extension);

        var bucketDirectory = Path.GetFullPath(Path.Combine(_rootDirectory, bucket));
        Directory.CreateDirectory(bucketDirectory);

        var fileName = $"{Guid.NewGuid():N}{extension}";
        var physicalPath = Path.GetFullPath(Path.Combine(bucketDirectory, fileName));

        var writeSucceeded = false;
        try
        {
            await using var outputStream = new FileStream(
                physicalPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                CopyBufferSize,
                useAsync: true);

            long totalWritten = headerLength;
            if (totalWritten > maxSizeBytes)
            {
                throw new PayloadTooLargeException("Dosya boyutu izin verilen sınırı aşıyor.");
            }

            await outputStream.WriteAsync(headerBuffer.AsMemory(0, headerLength), cancellationToken);

            var copyBuffer = new byte[CopyBufferSize];
            int bytesRead;
            while ((bytesRead = await file.Content.ReadAsync(copyBuffer, cancellationToken)) > 0)
            {
                totalWritten += bytesRead;
                if (totalWritten > maxSizeBytes)
                {
                    throw new PayloadTooLargeException("Dosya boyutu izin verilen sınırı aşıyor.");
                }

                await outputStream.WriteAsync(copyBuffer.AsMemory(0, bytesRead), cancellationToken);
            }

            await outputStream.FlushAsync(cancellationToken);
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

        return $"/api/v1/media/{bucket}/{fileName}";
    }

    private static string GetValidatedExtension(MediaUploadInput file)
    {
        var extension = Path.GetExtension(file.FileName?.Trim() ?? string.Empty).ToLowerInvariant();
        if (string.Equals(extension, ".svg", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(extension, ".svgz", StringComparison.OrdinalIgnoreCase) ||
            (!string.IsNullOrWhiteSpace(file.ContentType) &&
             file.ContentType.Contains("svg", StringComparison.OrdinalIgnoreCase)))
        {
            throw CreateValidationError("SVG dosyaları güvenlik nedeniyle yasaktır.");
        }

        if (!_mimeTypesByExtension.ContainsKey(extension))
        {
            throw CreateValidationError("Desteklenmeyen dosya uzantısı.");
        }

        return extension;
    }

    private static void ValidateDeclaredMimeType(string? contentType, MediaKind mediaKind)
    {
        if (string.IsNullOrWhiteSpace(contentType))
        {
            throw CreateValidationError("Dosya içerik türü (Content-Type) belirtilmelidir.");
        }

        var normalized = contentType.Split(';', 2)[0].Trim();
        var allowedMimeTypes = mediaKind switch
        {
            MediaKind.Video => MediaConstants.AllowedVideoMimeTypes,
            MediaKind.Audio => MediaConstants.AllowedAudioMimeTypes,
            _ => MediaConstants.AllowedImageMimeTypes
        };

        if (!allowedMimeTypes.Contains(normalized, StringComparer.OrdinalIgnoreCase))
        {
            throw CreateValidationError("Bildirilen Content-Type medya türüyle uyuşmuyor.");
        }
    }

    private static async Task<int> ReadHeaderBytesAsync(
        Stream stream,
        byte[] buffer,
        CancellationToken cancellationToken)
    {
        var totalRead = 0;
        while (totalRead < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(totalRead, buffer.Length - totalRead), cancellationToken);
            if (read == 0)
            {
                break;
            }

            totalRead += read;
        }

        return totalRead;
    }

    private static void EnsureNotSvgOrXmlPayload(ReadOnlySpan<byte> header)
    {
        var span = header;
        if (span.Length >= 3 && span[0] == 0xEF && span[1] == 0xBB && span[2] == 0xBF)
        {
            span = span[3..];
        }

        var textPreview = Encoding.UTF8.GetString(span).TrimStart();
        if (textPreview.StartsWith("<svg", StringComparison.OrdinalIgnoreCase) ||
            textPreview.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase) ||
            textPreview.StartsWith("<!DOCTYPE svg", StringComparison.OrdinalIgnoreCase) ||
            textPreview.StartsWith("<html", StringComparison.OrdinalIgnoreCase) ||
            textPreview.StartsWith("<script", StringComparison.OrdinalIgnoreCase))
        {
            throw CreateValidationError("SVG, XML veya betik içeren dosyalar güvenlik nedeniyle yasaktır.");
        }
    }

    private static void EnsureMagicBytesMatchExtension(ReadOnlySpan<byte> header, string extension)
    {
        var valid = extension switch
        {
            ".jpg" or ".jpeg" => header.Length >= 3 &&
                header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,

            ".png" => header.Length >= 8 &&
                header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,

            ".webp" => header.Length >= 12 &&
                header[0] == (byte)'R' && header[1] == (byte)'I' && header[2] == (byte)'F' && header[3] == (byte)'F' &&
                header[8] == (byte)'W' && header[9] == (byte)'E' && header[10] == (byte)'B' && header[11] == (byte)'P',

            ".mp4" => header.Length >= 12 &&
                header[4] == (byte)'f' && header[5] == (byte)'t' && header[6] == (byte)'y' && header[7] == (byte)'p',

            ".webm" => header.Length >= 4 &&
                header[0] == 0x1A && header[1] == 0x45 && header[2] == 0xDF && header[3] == 0xA3,

            ".mp3" => (header.Length >= 3 &&
                       header[0] == (byte)'I' && header[1] == (byte)'D' && header[2] == (byte)'3') ||
                      (header.Length >= 2 &&
                       header[0] == 0xFF && (header[1] & 0xE0) == 0xE0 && (header[1] & 0x06) != 0),

            ".wav" => header.Length >= 12 &&
                header[0] == (byte)'R' && header[1] == (byte)'I' && header[2] == (byte)'F' && header[3] == (byte)'F' &&
                header[8] == (byte)'W' && header[9] == (byte)'A' && header[10] == (byte)'V' && header[11] == (byte)'E',

            ".m4a" => header.Length >= 12 &&
                header[4] == (byte)'f' && header[5] == (byte)'t' && header[6] == (byte)'y' && header[7] == (byte)'p',

            _ => false
        };

        if (!valid)
        {
            throw CreateValidationError("Dosya imzası (magic bytes) bildirilen uzantı ile eşleşmiyor.");
        }
    }

    private static ValidationException CreateValidationError(string message)
    {
        return new ValidationException([new ValidationFailure("File", message)]);
    }

    [GeneratedRegex("^[a-fA-F0-9]{32}\\.(mp4|webm|jpg|jpeg|png|webp|mp3|wav|m4a)$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeMediaFileNameRegex();

    [GeneratedRegex("^/api/v1/media/(videos|photos|thumbnails|avatars|audios)/([a-fA-F0-9]{32}\\.(mp4|webm|jpg|jpeg|png|webp|mp3|wav|m4a))$", RegexOptions.CultureInvariant)]
    private static partial Regex MediaUrlPathRegex();
}
