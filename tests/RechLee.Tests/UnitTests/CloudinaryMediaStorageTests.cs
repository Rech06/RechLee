using System.Text;
using CloudinaryDotNet.Actions;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RechLee.Application.Abstractions.Media;
using RechLee.Application.Common;
using RechLee.Application.Common.Exceptions;
using RechLee.Application.DTOs.Media;
using RechLee.Domain.Enums;
using RechLee.Infrastructure;
using RechLee.Infrastructure.Media;
using RechLee.Infrastructure.Options;

namespace RechLee.Tests.UnitTests;

/// <summary>
/// CloudinaryMediaStorageService, CloudinaryGateway, paylaşılan doğrulama ve koşullu DI kayıtlarını test eder.
/// </summary>
public sealed class CloudinaryMediaStorageTests : IDisposable
{
    private const string TestCloudName = "demo-cloud";
    private const string TestApiKey = "super-secret-api-key-12345";
    private const string TestApiSecret = "ultra-secret-api-secret-67890";

    private readonly string _tempRoot;

    public CloudinaryMediaStorageTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"rechlee-cld-unit-{Guid.NewGuid():N}");
    }

    [Fact]
    public async Task SavePostMediaAsync_WhenSvgXmlSpoofedOrInvalidMagicBytes_ShouldThrowValidationExceptionWithoutCallingGateway()
    {
        // Arrange
        var gateway = new StubCloudinaryGateway();
        var storage = CreateStorage(gateway);

        using var svgStream = new MemoryStream(Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"></svg>"));
        using var spoofedXmlStream = new MemoryStream(Encoding.UTF8.GetBytes("<?xml version=\"1.0\"?><svg/>"));
        using var spoofedHtmlStream = new MemoryStream(Encoding.UTF8.GetBytes("<html><script>alert(1)</script></html>"));
        using var mismatchStream = new MemoryStream([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00]);
        using var wrongMimeStream = new MemoryStream([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10]);

        // Act & Assert
        await Assert.ThrowsAsync<ValidationException>(() => storage.SavePostMediaAsync(
            new MediaUploadInput(svgStream, "attack.svg", "image/svg+xml", svgStream.Length)));

        await Assert.ThrowsAsync<ValidationException>(() => storage.SavePostMediaAsync(
            new MediaUploadInput(spoofedXmlStream, "fake.jpg", "image/jpeg", spoofedXmlStream.Length)));

        await Assert.ThrowsAsync<ValidationException>(() => storage.SavePostMediaAsync(
            new MediaUploadInput(spoofedHtmlStream, "fake.png", "image/png", spoofedHtmlStream.Length)));

        await Assert.ThrowsAsync<ValidationException>(() => storage.SavePostMediaAsync(
            new MediaUploadInput(mismatchStream, "mismatch.jpg", "image/jpeg", mismatchStream.Length)));

        await Assert.ThrowsAsync<ValidationException>(() => storage.SavePostMediaAsync(
            new MediaUploadInput(wrongMimeStream, "photo.jpg", "video/mp4", wrongMimeStream.Length)));

        Assert.Equal(0, gateway.TotalUploadCalls);
    }

    [Fact]
    public async Task SaveAvatarAsync_WhenSpoofedSmallLengthButActualStreamExceedsLimit_ShouldThrowPayloadTooLargeException()
    {
        // Arrange
        var gateway = new StubCloudinaryGateway();
        var storage = CreateStorage(gateway);

        var oversizedBytes = new byte[MediaConstants.MaxAvatarSizeBytes + 128];
        oversizedBytes[0] = 0xFF;
        oversizedBytes[1] = 0xD8;
        oversizedBytes[2] = 0xFF;

        using var stream = new MemoryStream(oversizedBytes);
        var input = new MediaUploadInput(stream, "avatar.jpg", "image/jpeg", 1024);

        // Act
        var ex = await Assert.ThrowsAsync<PayloadTooLargeException>(() => storage.SaveAvatarAsync(input));

        // Assert
        Assert.Equal("PAYLOAD_TOO_LARGE", ex.ErrorCode);
        Assert.Equal(0, gateway.TotalUploadCalls);
    }

    [Fact]
    public async Task SaveAvatarAsync_WhenLimitBelowOneMegabyte_ShouldFormatSizeInKilobytesInsteadOfZeroMb()
    {
        // Arrange
        var gateway = new StubCloudinaryGateway();
        var storage = new CloudinaryMediaStorageService(
            gateway,
            Options.Create(new MediaStorageOptions
            {
                RootPath = _tempRoot,
                MaxAvatarSizeBytes = 512 * 1024
            }),
            Options.Create(new CloudinaryOptions
            {
                CloudName = TestCloudName,
                ApiKey = TestApiKey,
                ApiSecret = TestApiSecret,
                RootFolder = "rechlee"
            }),
            NullLogger<CloudinaryMediaStorageService>.Instance);

        var oversizedBytes = new byte[(512 * 1024) + 64];
        oversizedBytes[0] = 0xFF;
        oversizedBytes[1] = 0xD8;
        oversizedBytes[2] = 0xFF;

        using var stream = new MemoryStream(oversizedBytes);
        var input = new MediaUploadInput(stream, "avatar.jpg", "image/jpeg", oversizedBytes.Length);

        // Act
        var ex = await Assert.ThrowsAsync<PayloadTooLargeException>(() => storage.SaveAvatarAsync(input));

        // Assert
        Assert.Contains("512 KB", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("0 MB", ex.Message, StringComparison.Ordinal);
        Assert.Equal(0, gateway.TotalUploadCalls);
    }

    [Theory]
    [MemberData(nameof(ValidPostAndImagePayloads))]
    public async Task UploadImageAndVideoMethods_WhenValid_ShouldSetExpectedFolderPublicIdAndReturnSecureUrl(
        string uploadKind,
        string fileName,
        string contentType,
        byte[] payload,
        string expectedBucket,
        MediaType? expectedPostMediaType)
    {
        // Arrange
        var gateway = new StubCloudinaryGateway();
        var storage = CreateStorage(gateway, rootFolder: " /rechlee/ ");

        using var stream = new NonSeekableReadStream(payload);
        var input = new MediaUploadInput(stream, fileName, contentType, payload.Length);

        // Act
        string returnedUrl;
        if (uploadKind == "post")
        {
            var result = await storage.SavePostMediaAsync(input);
            Assert.Equal(expectedPostMediaType, result.MediaType);
            returnedUrl = result.UrlPath;
        }
        else if (uploadKind == "thumbnail")
        {
            returnedUrl = await storage.SaveThumbnailAsync(input);
        }
        else if (uploadKind == "avatar")
        {
            returnedUrl = await storage.SaveAvatarAsync(input);
        }
        else
        {
            returnedUrl = await storage.SaveAudioAsync(input);
        }

        // Assert
        Assert.StartsWith($"https://res.cloudinary.com/{TestCloudName}/", returnedUrl, StringComparison.Ordinal);

        var isImageUpload = uploadKind is "thumbnail" or "avatar" ||
                            (uploadKind == "post" && expectedPostMediaType == MediaType.Photo);

        if (isImageUpload)
        {
            var captured = Assert.Single(gateway.ImageUploads);
            Assert.Empty(gateway.VideoUploads);
            Assert.Equal(typeof(MemoryStream), captured.StreamType);
            AssertUploadParams(captured.Params, $"rechlee/{expectedBucket}", Path.GetExtension(fileName), payload, captured.CapturedBytes);
        }
        else
        {
            var captured = Assert.Single(gateway.VideoUploads);
            Assert.Empty(gateway.ImageUploads);
            Assert.Equal(typeof(MemoryStream), captured.StreamType);
            AssertUploadParams(captured.Params, $"rechlee/{expectedBucket}", Path.GetExtension(fileName), payload, captured.CapturedBytes);
        }
    }

    [Fact]
    public async Task SavePostMediaAsync_WhenFileExceedsInMemoryThreshold_ShouldStageViaTempFileAndUploadFullPayload()
    {
        // Arrange: > 5 MB geçerli MP4 akışı disk üzerinden staging akışına yönlendirilmelidir.
        var gateway = new StubCloudinaryGateway();
        var storage = CreateStorage(gateway);

        var largeMp4 = new byte[(5 * 1024 * 1024) + 4096];
        byte[] header =
        [
            0x00, 0x00, 0x00, 0x18,
            (byte)'f', (byte)'t', (byte)'y', (byte)'p',
            (byte)'i', (byte)'s', (byte)'o', (byte)'m',
            0x00, 0x00, 0x02, 0x00
        ];
        header.CopyTo(largeMp4, 0);
        largeMp4[^1] = 0x7A;

        using var stream = new MemoryStream(largeMp4);
        var input = new MediaUploadInput(stream, "large-reel.mp4", "video/mp4", largeMp4.Length);

        // Act
        var result = await storage.SavePostMediaAsync(input);

        // Assert
        Assert.Equal(MediaType.ReelsVideo, result.MediaType);
        var captured = Assert.Single(gateway.VideoUploads);
        Assert.Equal("rechlee/videos", captured.Params.Folder);
        Assert.Equal(typeof(FileStream), captured.StreamType);
        Assert.False(string.IsNullOrWhiteSpace(captured.TempFilePath));
        Assert.False(File.Exists(captured.TempFilePath));
        Assert.Equal(largeMp4.Length, captured.CapturedBytes.Length);
        Assert.Equal(largeMp4, captured.CapturedBytes);
    }

    [Fact]
    public async Task SavePostMediaAsync_WhenCloudinaryReturnsError_ShouldThrowInvalidOperationWithoutLeakingSecrets()
    {
        // Arrange
        var logger = new RecordingLogger<CloudinaryMediaStorageService>();
        var gateway = new StubCloudinaryGateway
        {
            NextImageResult = new ImageUploadResult
            {
                Error = new Error { Message = "Upstream upload rejected." }
            }
        };
        var storage = CreateStorage(gateway, logger: logger);

        byte[] jpegPayload = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46];
        using var stream = new MemoryStream(jpegPayload);
        var input = new MediaUploadInput(stream, "photo.jpg", "image/jpeg", jpegPayload.Length);

        // Act
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => storage.SavePostMediaAsync(input));

        // Assert
        Assert.Contains("Upstream upload rejected.", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(TestApiSecret, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(TestApiKey, ex.Message, StringComparison.Ordinal);

        var logEntry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Error, logEntry.Level);
        Assert.Contains(MediaConstants.PhotosBucket, logEntry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(TestApiSecret, logEntry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(TestApiKey, logEntry.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SavePostMediaAsync_WhenCloudinaryReturnsNullSecureUrl_ShouldThrowInvalidOperationException()
    {
        // Arrange
        var gateway = new StubCloudinaryGateway
        {
            NextVideoResult = new VideoUploadResult { SecureUrl = null }
        };
        var storage = CreateStorage(gateway);

        byte[] mp4Payload =
        [
            0x00, 0x00, 0x00, 0x18,
            (byte)'f', (byte)'t', (byte)'y', (byte)'p',
            (byte)'i', (byte)'s', (byte)'o', (byte)'m'
        ];
        using var stream = new MemoryStream(mp4Payload);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => storage.SavePostMediaAsync(
            new MediaUploadInput(stream, "reel.mp4", "video/mp4", mp4Payload.Length)));
    }

    [Fact]
    public void GetMediaFile_ShouldAlwaysReturnNull()
    {
        // Arrange
        var storage = CreateStorage(new StubCloudinaryGateway());

        // Act
        var descriptor = storage.GetMediaFile(MediaConstants.PhotosBucket, "0123456789abcdef0123456789abcdef.jpg");

        // Assert
        Assert.Null(descriptor);
    }

    [Theory]
    [InlineData("https://res.cloudinary.com/demo-cloud/image/upload/v1700000/rechlee/photos/abc.jpg", "rechlee/photos/abc", ResourceType.Image)]
    [InlineData("https://res.cloudinary.com/DEMO-CLOUD/video/upload/q_auto/v1700000/rechlee/videos/xyz.mp4", "rechlee/videos/xyz", ResourceType.Video)]
    [InlineData("https://res.cloudinary.com/demo-cloud/video/upload/rechlee/audios/def.mp3", "rechlee/audios/def", ResourceType.Video)]
    [InlineData("https://res.cloudinary.com/demo-cloud/image/upload/c_fill,w_400,h_400/f_auto/rechlee/avatars/user1.webp", "rechlee/avatars/user1", ResourceType.Image)]
    public void TryDeleteMedia_WhenValidCloudinaryUrl_ShouldExtractPublicIdAndResourceTypeAndCallDestroy(
        string urlPath,
        string expectedPublicId,
        ResourceType expectedResourceType)
    {
        // Arrange
        var gateway = new StubCloudinaryGateway();
        var storage = CreateStorage(gateway);

        // Act
        storage.TryDeleteMedia(urlPath);

        // Assert
        var deletion = Assert.Single(gateway.Deletions);
        Assert.Equal(expectedPublicId, deletion.PublicId);
        Assert.Equal(expectedResourceType, deletion.ResourceType);
        Assert.True(deletion.Invalidate);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("/api/v1/media/photos/0123456789abcdef0123456789abcdef.jpg")]
    [InlineData("https://res.cloudinary.com/other-cloud/image/upload/v1700000/rechlee/photos/abc.jpg")]
    [InlineData("https://evil.example.com/demo-cloud/image/upload/v1700000/rechlee/photos/abc.jpg")]
    [InlineData("http://res.cloudinary.com/demo-cloud/image/upload/v1700000/rechlee/photos/abc.jpg")]
    [InlineData("https://res.cloudinary.com/demo-cloud/raw/upload/v1700000/rechlee/photos/abc.jpg")]
    public void TryDeleteMedia_WhenLocalOtherCloudOrInvalidUrl_ShouldIgnoreWithoutCallingDestroy(string? urlPath)
    {
        // Arrange
        var gateway = new StubCloudinaryGateway();
        var storage = CreateStorage(gateway);

        // Act
        storage.TryDeleteMedia(urlPath);

        // Assert
        Assert.Empty(gateway.Deletions);
    }

    [Fact]
    public void TryDeleteMedia_WhenDestroyReturnsErrorOrThrows_ShouldLogWarningWithoutThrowing()
    {
        // Arrange
        var logger = new RecordingLogger<CloudinaryMediaStorageService>();
        var gatewayWithError = new StubCloudinaryGateway
        {
            NextDeletionResult = new DeletionResult { Error = new Error { Message = "Not found" } }
        };
        var storage1 = CreateStorage(gatewayWithError, logger: logger);

        var throwingGateway = new StubCloudinaryGateway
        {
            DestroyException = new HttpRequestException("Network failure")
        };
        var storage2 = CreateStorage(throwingGateway, logger: logger);

        const string validUrl = "https://res.cloudinary.com/demo-cloud/image/upload/v1700000/rechlee/photos/abc.jpg";

        // Act
        storage1.TryDeleteMedia(validUrl);
        storage2.TryDeleteMedia(validUrl);

        // Assert
        Assert.Equal(2, logger.Entries.Count);
        Assert.All(logger.Entries, entry => Assert.Equal(LogLevel.Warning, entry.Level));
    }

    [Theory]
    [InlineData("", "key", "secret")]
    [InlineData("demo", "", "secret")]
    [InlineData("demo", "key", "")]
    public void CloudinaryGateway_WhenCredentialsMissing_ShouldThrowInvalidOperationWithoutLeakingSecrets(
        string cloudName,
        string apiKey,
        string apiSecret)
    {
        // Arrange
        var options = Options.Create(new CloudinaryOptions
        {
            CloudName = cloudName,
            ApiKey = apiKey,
            ApiSecret = apiSecret
        });

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => new CloudinaryGateway(options));

        // Assert
        if (!string.IsNullOrEmpty(apiSecret))
        {
            Assert.DoesNotContain(apiSecret, ex.Message, StringComparison.Ordinal);
        }

        if (!string.IsNullOrEmpty(apiKey))
        {
            Assert.DoesNotContain(apiKey, ex.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void AddInfrastructure_WhenCloudinaryCloudNameEmpty_ShouldRegisterMagicByteMediaStorageService()
    {
        // Arrange
        var configuration = BuildConfiguration(new Dictionary<string, string?>
        {
            ["Cloudinary:CloudName"] = "",
            ["Cloudinary:ApiKey"] = "",
            ["Cloudinary:ApiSecret"] = ""
        });
        var services = CreateBaseServices();

        // Act
        services.AddInfrastructure(configuration);
        using var provider = services.BuildServiceProvider();
        var resolved = provider.GetRequiredService<IMediaStorageService>();

        // Assert
        Assert.IsType<MagicByteMediaStorageService>(resolved);
        Assert.Null(provider.GetService<ICloudinaryGateway>());
    }

    [Theory]
    [InlineData("", "secret")]
    [InlineData("key", "")]
    [InlineData("   ", "   ")]
    public void AddInfrastructure_WhenCloudNameConfiguredButKeyOrSecretMissing_ShouldThrowInvalidOperationException(
        string apiKey,
        string apiSecret)
    {
        // Arrange
        var configuration = BuildConfiguration(new Dictionary<string, string?>
        {
            ["Cloudinary:CloudName"] = TestCloudName,
            ["Cloudinary:ApiKey"] = apiKey,
            ["Cloudinary:ApiSecret"] = apiSecret
        });
        var services = CreateBaseServices();

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => services.AddInfrastructure(configuration));

        // Assert
        Assert.DoesNotContain(TestApiSecret, ex.Message, StringComparison.Ordinal);
        if (!string.IsNullOrWhiteSpace(apiSecret))
        {
            Assert.DoesNotContain(apiSecret, ex.Message, StringComparison.Ordinal);
        }

        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            Assert.DoesNotContain(apiKey, ex.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void AddInfrastructure_WhenCloudinaryFullyConfigured_ShouldRegisterCloudinaryMediaStorageService()
    {
        // Arrange
        var configuration = BuildConfiguration(new Dictionary<string, string?>
        {
            ["Cloudinary:CloudName"] = TestCloudName,
            ["Cloudinary:ApiKey"] = TestApiKey,
            ["Cloudinary:ApiSecret"] = TestApiSecret,
            ["Cloudinary:RootFolder"] = "rechlee"
        });
        var services = CreateBaseServices();

        // Act
        services.AddInfrastructure(configuration);
        using var provider = services.BuildServiceProvider();
        var resolvedStorage = provider.GetRequiredService<IMediaStorageService>();
        var resolvedGateway = provider.GetRequiredService<ICloudinaryGateway>();

        // Assert
        Assert.IsType<CloudinaryMediaStorageService>(resolvedStorage);
        Assert.IsType<CloudinaryGateway>(resolvedGateway);
    }

    public static IEnumerable<object?[]> ValidPostAndImagePayloads()
    {
        yield return
        [
            "post",
            "photo.jpg",
            "image/jpeg",
            new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46 },
            MediaConstants.PhotosBucket,
            MediaType.Photo
        ];

        yield return
        [
            "post",
            "reel.mp4",
            "video/mp4",
            new byte[]
            {
                0x00, 0x00, 0x00, 0x18,
                (byte)'f', (byte)'t', (byte)'y', (byte)'p',
                (byte)'i', (byte)'s', (byte)'o', (byte)'m',
                0x00, 0x00, 0x02, 0x00
            },
            MediaConstants.VideosBucket,
            MediaType.ReelsVideo
        ];

        yield return
        [
            "thumbnail",
            "thumb.png",
            "image/png",
            new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00 },
            MediaConstants.ThumbnailsBucket,
            null
        ];

        yield return
        [
            "avatar",
            "avatar.webp",
            "image/webp",
            new byte[]
            {
                (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0x24, 0x00, 0x00, 0x00,
                (byte)'W', (byte)'E', (byte)'B', (byte)'P', (byte)'V', (byte)'P', (byte)'8', (byte)' '
            },
            MediaConstants.AvatarsBucket,
            null
        ];

        yield return
        [
            "audio",
            "track.mp3",
            "audio/mpeg",
            new byte[] { (byte)'I', (byte)'D', (byte)'3', 0x03, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 },
            MediaConstants.AudiosBucket,
            null
        ];

        yield return
        [
            "audio",
            "track.wav",
            "audio/wav",
            new byte[]
            {
                (byte)'R', (byte)'I', (byte)'F', (byte)'F',
                0x24, 0x00, 0x00, 0x00,
                (byte)'W', (byte)'A', (byte)'V', (byte)'E',
                (byte)'f', (byte)'m', (byte)'t', (byte)' '
            },
            MediaConstants.AudiosBucket,
            null
        ];

        yield return
        [
            "audio",
            "track.m4a",
            "audio/mp4",
            new byte[]
            {
                0x00, 0x00, 0x00, 0x18,
                (byte)'f', (byte)'t', (byte)'y', (byte)'p',
                (byte)'M', (byte)'4', (byte)'A', (byte)' ',
                0x00, 0x00, 0x00, 0x00
            },
            MediaConstants.AudiosBucket,
            null
        ];
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private CloudinaryMediaStorageService CreateStorage(
        ICloudinaryGateway gateway,
        string rootFolder = "rechlee",
        ILogger<CloudinaryMediaStorageService>? logger = null)
    {
        return new CloudinaryMediaStorageService(
            gateway,
            Options.Create(new MediaStorageOptions { RootPath = _tempRoot }),
            Options.Create(new CloudinaryOptions
            {
                CloudName = TestCloudName,
                ApiKey = TestApiKey,
                ApiSecret = TestApiSecret,
                RootFolder = rootFolder
            }),
            logger ?? NullLogger<CloudinaryMediaStorageService>.Instance);
    }

    private ServiceCollection CreateBaseServices()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IHostEnvironment>(new StubHostEnvironment(_tempRoot));
        return services;
    }

    private static IConfiguration BuildConfiguration(Dictionary<string, string?> values)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();
    }

    private static void AssertUploadParams(
        ImageUploadParams uploadParams,
        string expectedFolder,
        string expectedExtension,
        byte[] expectedBytes,
        byte[] capturedBytes)
    {
        Assert.Equal(expectedFolder, uploadParams.Folder);
        Assert.False(string.IsNullOrWhiteSpace(uploadParams.PublicId));
        Assert.Equal(32, uploadParams.PublicId.Length);
        Assert.True(Guid.TryParseExact(uploadParams.PublicId, "N", out _));
        Assert.False(uploadParams.Overwrite);
        Assert.False(uploadParams.UseFilename);
        Assert.False(uploadParams.UniqueFilename);
        Assert.NotNull(uploadParams.File);
        Assert.Equal($"{uploadParams.PublicId}{expectedExtension}", uploadParams.File.FileName);
        Assert.Equal(expectedBytes, capturedBytes);
    }

    private sealed class StubCloudinaryGateway : ICloudinaryGateway
    {
        public List<(ImageUploadParams Params, byte[] CapturedBytes, Type StreamType, string? TempFilePath)> ImageUploads { get; } = [];
        public List<(VideoUploadParams Params, byte[] CapturedBytes, Type StreamType, string? TempFilePath)> VideoUploads { get; } = [];
        public List<DeletionParams> Deletions { get; } = [];

        public ImageUploadResult? NextImageResult { get; init; }
        public VideoUploadResult? NextVideoResult { get; init; }
        public DeletionResult? NextDeletionResult { get; init; }
        public Exception? DestroyException { get; init; }

        public int TotalUploadCalls => ImageUploads.Count + VideoUploads.Count;

        public Task<ImageUploadResult> UploadImageAsync(
            ImageUploadParams uploadParams,
            CancellationToken cancellationToken = default)
        {
            var stream = uploadParams.File.Stream;
            var bytes = ReadStreamSnapshot(stream);
            ImageUploads.Add((uploadParams, bytes, stream.GetType(), (stream as FileStream)?.Name));

            var result = NextImageResult ?? new ImageUploadResult
            {
                SecureUrl = new Uri($"https://res.cloudinary.com/{TestCloudName}/image/upload/v1700000/{uploadParams.Folder}/{uploadParams.PublicId}.jpg")
            };

            return Task.FromResult(result);
        }

        public Task<VideoUploadResult> UploadVideoAsync(
            VideoUploadParams uploadParams,
            CancellationToken cancellationToken = default)
        {
            var stream = uploadParams.File.Stream;
            var bytes = ReadStreamSnapshot(stream);
            VideoUploads.Add((uploadParams, bytes, stream.GetType(), (stream as FileStream)?.Name));

            var result = NextVideoResult ?? new VideoUploadResult
            {
                SecureUrl = new Uri($"https://res.cloudinary.com/{TestCloudName}/video/upload/v1700000/{uploadParams.Folder}/{uploadParams.PublicId}.mp4")
            };

            return Task.FromResult(result);
        }

        public DeletionResult Destroy(DeletionParams deletionParams)
        {
            Deletions.Add(deletionParams);
            if (DestroyException is not null)
            {
                throw DestroyException;
            }

            return NextDeletionResult ?? new DeletionResult { Result = "ok" };
        }

        private static byte[] ReadStreamSnapshot(Stream stream)
        {
            Assert.True(stream.CanSeek);
            Assert.Equal(0, stream.Position);

            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            return buffer.ToArray();
        }
    }

    private sealed class NonSeekableReadStream(byte[] data) : Stream
    {
        private readonly MemoryStream _inner = new(data, writable: false);

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => _inner.ReadAsync(buffer, cancellationToken);

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => _inner.ReadAsync(buffer, offset, count, cancellationToken);

        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Entries.Add((logLevel, formatter(state, exception)));
        }
    }

    private sealed class StubHostEnvironment(string contentRootPath) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "RechLee.Tests";
        public string ContentRootPath { get; set; } = contentRootPath;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
