using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Options;
using RechLee.Infrastructure.Options;

namespace RechLee.Infrastructure.Media;

/// <summary>
/// Test edilebilirlik için Cloudinary SDK işlemlerini soyutlayan ince dahili ağ geçidi.
/// </summary>
internal interface ICloudinaryGateway
{
    Task<ImageUploadResult> UploadImageAsync(
        ImageUploadParams uploadParams,
        CancellationToken cancellationToken = default);

    Task<VideoUploadResult> UploadVideoAsync(
        VideoUploadParams uploadParams,
        CancellationToken cancellationToken = default);

    DeletionResult Destroy(DeletionParams deletionParams);
}

/// <summary>
/// CloudinaryDotNet istemcisini güvenli yapılandırma doğrulamasıyla sarmalar.
/// </summary>
internal sealed class CloudinaryGateway : ICloudinaryGateway
{
    private readonly Cloudinary _cloudinary;

    public CloudinaryGateway(IOptions<CloudinaryOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.CloudName) ||
            string.IsNullOrWhiteSpace(settings.ApiKey) ||
            string.IsNullOrWhiteSpace(settings.ApiSecret))
        {
            throw new InvalidOperationException(
                "Cloudinary yapılandırması eksik: CloudName, ApiKey ve ApiSecret değerleri boş olamaz.");
        }

        var account = new Account(
            settings.CloudName.Trim(),
            settings.ApiKey.Trim(),
            settings.ApiSecret.Trim());

        _cloudinary = new Cloudinary(account)
        {
            Api = { Secure = true }
        };
    }

    public Task<ImageUploadResult> UploadImageAsync(
        ImageUploadParams uploadParams,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(uploadParams);
        return _cloudinary.UploadAsync(uploadParams, cancellationToken);
    }

    public Task<VideoUploadResult> UploadVideoAsync(
        VideoUploadParams uploadParams,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(uploadParams);
        return _cloudinary.UploadAsync(uploadParams, cancellationToken);
    }

    public DeletionResult Destroy(DeletionParams deletionParams)
    {
        ArgumentNullException.ThrowIfNull(deletionParams);
        return _cloudinary.Destroy(deletionParams);
    }
}
