using System.Text.RegularExpressions;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RechLee.Application.Abstractions.Media;
using RechLee.Application.Common;
using RechLee.Application.DTOs.Media;
using RechLee.Infrastructure.Options;

namespace RechLee.Infrastructure.Media;

/// <summary>
/// Magic-byte, SVG/XML ve boyut doğrulamasından geçen medyaları kalıcı olarak Cloudinary üzerinde depolar.
/// </summary>
internal sealed partial class CloudinaryMediaStorageService : IMediaStorageService
{
    private const long InMemoryThresholdBytes = 5L * 1024 * 1024;
    private const string CloudinaryCdnHost = "res.cloudinary.com";

    private readonly ICloudinaryGateway _gateway;
    private readonly MediaStorageOptions _storageOptions;
    private readonly ILogger<CloudinaryMediaStorageService> _logger;
    private readonly string _normalizedRootFolder;
    private readonly string _rootFirstSegment;
    private readonly string _normalizedCloudName;

    public CloudinaryMediaStorageService(
        ICloudinaryGateway gateway,
        IOptions<MediaStorageOptions> storageOptions,
        IOptions<CloudinaryOptions> cloudinaryOptions,
        ILogger<CloudinaryMediaStorageService> logger)
    {
        ArgumentNullException.ThrowIfNull(gateway);
        ArgumentNullException.ThrowIfNull(storageOptions);
        ArgumentNullException.ThrowIfNull(cloudinaryOptions);
        ArgumentNullException.ThrowIfNull(logger);

        _gateway = gateway;
        _storageOptions = storageOptions.Value;
        _logger = logger;

        var settings = cloudinaryOptions.Value;
        var trimmedRoot = settings.RootFolder?.Trim().Trim('/') ?? string.Empty;
        _normalizedRootFolder = string.IsNullOrWhiteSpace(trimmedRoot) ? "rechlee" : trimmedRoot;
        _rootFirstSegment = _normalizedRootFolder.Split('/', StringSplitOptions.RemoveEmptyEntries)[0];
        _normalizedCloudName = settings.CloudName?.Trim() ?? string.Empty;
    }

    public async Task<StoredMediaResult> SavePostMediaAsync(
        MediaUploadInput file,
        CancellationToken cancellationToken = default)
    {
        var target = MediaValidationHelper.ResolvePostTarget(file, _storageOptions);
        var secureUrl = await UploadValidatedFileAsync(file, target, cancellationToken);
        return new StoredMediaResult(secureUrl, target.PostMediaType!.Value);
    }

    public Task<string> SaveThumbnailAsync(
        MediaUploadInput file,
        CancellationToken cancellationToken = default)
        => UploadValidatedFileAsync(file, MediaValidationHelper.ResolveThumbnailTarget(file, _storageOptions), cancellationToken);

    public Task<string> SaveAvatarAsync(
        MediaUploadInput file,
        CancellationToken cancellationToken = default)
        => UploadValidatedFileAsync(file, MediaValidationHelper.ResolveAvatarTarget(file, _storageOptions), cancellationToken);

    public Task<string> SaveAudioAsync(
        MediaUploadInput file,
        CancellationToken cancellationToken = default)
        => UploadValidatedFileAsync(file, MediaValidationHelper.ResolveAudioTarget(file, _storageOptions), cancellationToken);

    public MediaFileDescriptor? GetMediaFile(string bucket, string fileName)
    {
        // Cloudinary üzerinde barındırılan medyalar doğrudan CDN URL'si üzerinden sunulur.
        return null;
    }

    public void TryDeleteMedia(string? urlPath)
    {
        if (string.IsNullOrWhiteSpace(urlPath))
        {
            return;
        }

        if (!TryExtractDestroyTarget(urlPath, out var resourceType, out var publicId))
        {
            return;
        }

        try
        {
            var deletionResult = _gateway.Destroy(new DeletionParams(publicId)
            {
                ResourceType = resourceType,
                Invalidate = true
            });

            if (deletionResult?.Error is not null)
            {
                _logger.LogWarning(
                    "Cloudinary medya silme hatası. PublicId: {PublicId}, ResourceType: {ResourceType}, Hata: {ErrorMessage}",
                    publicId,
                    resourceType,
                    deletionResult.Error.Message);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Cloudinary medya silme sırasında beklenmeyen hata oluştu. PublicId: {PublicId}, ResourceType: {ResourceType}",
                publicId,
                resourceType);
        }
    }

    private async Task<string> UploadValidatedFileAsync(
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

        await using Stream stagingStream = file.Length > InMemoryThresholdBytes
            ? CreateTempUploadFileStream(target.Extension)
            : new MemoryStream();

        await MediaValidationHelper.CopyValidatedToStreamAsync(
            file.Content,
            headerBuffer,
            headerLength,
            stagingStream,
            target.MaxSizeBytes,
            cancellationToken);

        stagingStream.Position = 0;

        var publicId = Guid.NewGuid().ToString("N");
        var folder = $"{_normalizedRootFolder}/{target.Bucket}";
        var fileDescription = new FileDescription($"{publicId}{target.Extension}", stagingStream);

        UploadResult uploadResult;
        if (target.Kind == MediaKind.Image)
        {
            var uploadParams = CreateUploadParams<ImageUploadParams>(folder, publicId, fileDescription);
            uploadResult = await _gateway.UploadImageAsync(uploadParams, cancellationToken);
        }
        else
        {
            var uploadParams = CreateUploadParams<VideoUploadParams>(folder, publicId, fileDescription);
            uploadResult = await _gateway.UploadVideoAsync(uploadParams, cancellationToken);
        }

        if (uploadResult is null || uploadResult.Error is not null || uploadResult.SecureUrl is null)
        {
            var errorMessage = uploadResult?.Error?.Message ?? "Cloudinary geçerli bir SecureUrl döndürmedi.";
            _logger.LogError(
                "Cloudinary medya yüklemesi başarısız oldu. Bucket: {Bucket}, Hata: {ErrorMessage}",
                target.Bucket,
                errorMessage);

            throw new InvalidOperationException($"Cloudinary medya yüklemesi başarısız oldu: {errorMessage}");
        }

        return uploadResult.SecureUrl.ToString();
    }

    private static TParams CreateUploadParams<TParams>(
        string folder,
        string publicId,
        FileDescription fileDescription)
        where TParams : ImageUploadParams, new()
    {
        return new TParams
        {
            Folder = folder,
            PublicId = publicId,
            Overwrite = false,
            UseFilename = false,
            UniqueFilename = false,
            File = fileDescription
        };
    }

    private static FileStream CreateTempUploadFileStream(string extension)
    {
        var tempFilePath = Path.Combine(Path.GetTempPath(), $"rechlee-cloudinary-{Guid.NewGuid():N}{extension}");
        return new FileStream(
            tempFilePath,
            FileMode.CreateNew,
            FileAccess.ReadWrite,
            FileShare.None,
            MediaValidationHelper.CopyBufferSize,
            FileOptions.DeleteOnClose | FileOptions.Asynchronous);
    }

    private bool TryExtractDestroyTarget(
        string urlPath,
        out ResourceType resourceType,
        out string publicId)
    {
        resourceType = ResourceType.Image;
        publicId = string.Empty;

        if (string.IsNullOrWhiteSpace(_normalizedCloudName) ||
            !Uri.TryCreate(urlPath.Trim(), UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(uri.Host, CloudinaryCdnHost, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length < 4 ||
            !string.Equals(segments[0], _normalizedCloudName, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(segments[2], "upload", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.Equals(segments[1], "image", StringComparison.OrdinalIgnoreCase))
        {
            resourceType = ResourceType.Image;
        }
        else if (string.Equals(segments[1], "video", StringComparison.OrdinalIgnoreCase))
        {
            resourceType = ResourceType.Video;
        }
        else
        {
            return false;
        }

        var remaining = segments.AsSpan(3);
        var startIndex = FindPublicIdStartIndex(remaining);
        if (startIndex >= remaining.Length)
        {
            return false;
        }

        if (remaining.Length - startIndex == 1 && VersionSegmentRegex().IsMatch(remaining[startIndex]))
        {
            return false;
        }

        var joined = string.Join('/', remaining[startIndex..].ToArray());
        var lastSlash = joined.LastIndexOf('/');
        var lastDot = joined.LastIndexOf('.');
        var extractedPublicId = lastDot > lastSlash
            ? joined[..lastDot]
            : joined;

        if (string.IsNullOrWhiteSpace(extractedPublicId))
        {
            return false;
        }

        publicId = extractedPublicId;
        return true;
    }

    private int FindPublicIdStartIndex(ReadOnlySpan<string> remaining)
    {
        for (var i = 0; i < remaining.Length - 1; i++)
        {
            if (VersionSegmentRegex().IsMatch(remaining[i]))
            {
                return i + 1;
            }
        }

        var index = 0;
        while (index < remaining.Length - 1)
        {
            var segment = remaining[index];
            if (string.Equals(segment, _rootFirstSegment, StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            if (!IsTransformationSegment(segment))
            {
                break;
            }

            index++;
        }

        return index;
    }

    private static bool IsTransformationSegment(string segment)
    {
        return segment.Contains(',') ||
               segment.Contains(':') ||
               TransformationTokenRegex().IsMatch(segment);
    }

    [GeneratedRegex("^v\\d+$", RegexOptions.CultureInvariant)]
    private static partial Regex VersionSegmentRegex();

    [GeneratedRegex("^[a-z]{1,3}_[^/]+$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex TransformationTokenRegex();
}
