using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using FluentValidation;
using FluentValidation.Results;
using RechLee.Application.Common;
using RechLee.Application.Common.Exceptions;
using RechLee.Application.DTOs.Media;
using RechLee.Domain.Enums;
using RechLee.Infrastructure.Options;

namespace RechLee.Infrastructure.Media;

/// <summary>
/// Doğrulama sırasında medya dosyasının genel kategorisini belirtir.
/// </summary>
internal enum MediaKind
{
    Image,
    Video,
    Audio
}

/// <summary>
/// Doğrulanmış medya yükleme işlemi için hedef bucket, uzantı ve boyut sınırı bilgisini taşır.
/// </summary>
internal readonly record struct MediaUploadTarget(
    string Bucket,
    string Extension,
    long MaxSizeBytes,
    MediaKind Kind,
    MediaType? PostMediaType = null);

/// <summary>
/// Tüm medya depolama sağlayıcıları için paylaşılan uzantı, MIME, SVG/XML engelleme, magic-byte ve boyut sınırı doğrulayıcısı.
/// </summary>
internal static class MediaValidationHelper
{
    internal const int HeaderProbeLength = 512;
    internal const int CopyBufferSize = 81920;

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

    internal static MediaUploadTarget ResolvePostTarget(MediaUploadInput file, MediaStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(options);

        var extension = GetValidatedExtension(file);
        if (MediaConstants.IsVideoExtension(extension))
        {
            var maxVideoSize = ResolveMaxSizeBytes(options.MaxVideoSizeBytes, MediaConstants.MaxVideoSizeBytes);
            return new MediaUploadTarget(
                MediaConstants.VideosBucket,
                extension,
                maxVideoSize,
                MediaKind.Video,
                MediaType.ReelsVideo);
        }

        if (MediaConstants.IsImageExtension(extension))
        {
            var maxPhotoSize = ResolveMaxSizeBytes(options.MaxPhotoSizeBytes, MediaConstants.MaxPhotoSizeBytes);
            return new MediaUploadTarget(
                MediaConstants.PhotosBucket,
                extension,
                maxPhotoSize,
                MediaKind.Image,
                MediaType.Photo);
        }

        throw CreateValidationError("Desteklenmeyen medya uzantısı.");
    }

    internal static MediaUploadTarget ResolveThumbnailTarget(MediaUploadInput file, MediaStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return ResolveImageTarget(
            file,
            MediaConstants.ThumbnailsBucket,
            options.MaxThumbnailSizeBytes,
            MediaConstants.MaxThumbnailSizeBytes,
            "Thumbnail yalnızca .jpg, .jpeg, .png veya .webp olabilir.");
    }

    internal static MediaUploadTarget ResolveAvatarTarget(MediaUploadInput file, MediaStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return ResolveImageTarget(
            file,
            MediaConstants.AvatarsBucket,
            options.MaxAvatarSizeBytes,
            MediaConstants.MaxAvatarSizeBytes,
            "Avatar yalnızca .jpg, .jpeg, .png veya .webp olabilir.");
    }

    private static MediaUploadTarget ResolveImageTarget(
        MediaUploadInput file,
        string bucket,
        long configuredMaxSizeBytes,
        long defaultMaxSizeBytes,
        string invalidExtensionMessage)
    {
        ArgumentNullException.ThrowIfNull(file);

        var extension = GetValidatedExtension(file);
        if (!MediaConstants.IsImageExtension(extension))
        {
            throw CreateValidationError(invalidExtensionMessage);
        }

        var maxSizeBytes = ResolveMaxSizeBytes(configuredMaxSizeBytes, defaultMaxSizeBytes);
        return new MediaUploadTarget(bucket, extension, maxSizeBytes, MediaKind.Image);
    }

    internal static MediaUploadTarget ResolveAudioTarget(MediaUploadInput file, MediaStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(options);

        var extension = GetValidatedExtension(file);
        if (!MediaConstants.IsAudioExtension(extension))
        {
            throw CreateValidationError("Ses dosyası yalnızca .mp3, .wav veya .m4a olabilir.");
        }

        var maxAudioSize = ResolveMaxSizeBytes(options.MaxAudioSizeBytes, MediaConstants.MaxAudioSizeBytes);
        return new MediaUploadTarget(MediaConstants.AudiosBucket, extension, maxAudioSize, MediaKind.Audio);
    }

    internal static string GetValidatedExtension(MediaUploadInput file)
    {
        ArgumentNullException.ThrowIfNull(file);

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

    internal static long ResolveMaxSizeBytes(long configuredValue, long defaultValue)
    {
        return configuredValue > 0 ? configuredValue : defaultValue;
    }

    internal static bool TryGetMimeType(string extension, [NotNullWhen(true)] out string? contentType)
    {
        if (string.IsNullOrWhiteSpace(extension))
        {
            contentType = null;
            return false;
        }

        return _mimeTypesByExtension.TryGetValue(extension.Trim(), out contentType);
    }

    internal static async Task<(byte[] HeaderBuffer, int HeaderLength)> ValidateAndReadHeaderAsync(
        MediaUploadInput file,
        long maxSizeBytes,
        MediaKind mediaKind,
        string extension,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxSizeBytes);

        if (file.Length <= 0)
        {
            throw CreateValidationError("Yüklenen dosya boş olamaz.");
        }

        if (file.Length > maxSizeBytes)
        {
            throw new PayloadTooLargeException(
                $"Dosya boyutu izin verilen sınırı ({FormatSizeLimit(maxSizeBytes)}) aşıyor.",
                "PAYLOAD_TOO_LARGE");
        }

        ValidateDeclaredMimeType(file.ContentType, mediaKind);

        if (file.Content is null)
        {
            throw CreateValidationError("Yüklenen dosya içeriği okunamadı veya boş.");
        }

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

        return (headerBuffer, headerLength);
    }

    internal static async Task CopyValidatedToStreamAsync(
        Stream source,
        byte[] headerBuffer,
        int headerLength,
        Stream destination,
        long maxSizeBytes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(headerBuffer);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentOutOfRangeException.ThrowIfNegative(headerLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(headerLength, headerBuffer.Length);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxSizeBytes);

        long totalWritten = headerLength;
        if (totalWritten > maxSizeBytes)
        {
            throw new PayloadTooLargeException("Dosya boyutu izin verilen sınırı aşıyor.");
        }

        if (headerLength > 0)
        {
            await destination.WriteAsync(headerBuffer.AsMemory(0, headerLength), cancellationToken);
        }

        var copyBuffer = ArrayPool<byte>.Shared.Rent(CopyBufferSize);
        try
        {
            int bytesRead;
            while ((bytesRead = await source.ReadAsync(copyBuffer.AsMemory(0, CopyBufferSize), cancellationToken)) > 0)
            {
                totalWritten += bytesRead;
                if (totalWritten > maxSizeBytes)
                {
                    throw new PayloadTooLargeException("Dosya boyutu izin verilen sınırı aşıyor.");
                }

                await destination.WriteAsync(copyBuffer.AsMemory(0, bytesRead), cancellationToken);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(copyBuffer);
        }

        await destination.FlushAsync(cancellationToken);
    }

    internal static ValidationException CreateValidationError(string message)
    {
        return new ValidationException([new ValidationFailure("File", message)]);
    }

    private static string FormatSizeLimit(long bytes)
    {
        const long megabyte = 1024L * 1024L;
        const long kilobyte = 1024L;

        if (bytes >= megabyte)
        {
            return $"{bytes / megabyte} MB";
        }

        if (bytes >= kilobyte)
        {
            return $"{bytes / kilobyte} KB";
        }

        return $"{bytes} byte";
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
}
