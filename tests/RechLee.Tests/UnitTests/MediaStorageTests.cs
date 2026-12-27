using System.Text;
using FluentValidation;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RechLee.Application.Common;
using RechLee.Application.Common.Exceptions;
using RechLee.Application.DTOs.Media;
using RechLee.Domain.Enums;
using RechLee.Infrastructure.Media;
using RechLee.Infrastructure.Options;

namespace RechLee.Tests.UnitTests;

/// <summary>
/// MagicByteMediaStorageService dosya imzası, SVG engelleme, boyut limiti ve path traversal korumasını doğrular.
/// </summary>
public sealed class MediaStorageTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly MagicByteMediaStorageService _storage;

    public MediaStorageTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"rechlee-media-unit-{Guid.NewGuid():N}");
        var options = Options.Create(new MediaStorageOptions { RootPath = _tempRoot });
        _storage = new MagicByteMediaStorageService(
            options,
            new StubHostEnvironment(_tempRoot),
            NullLogger<MagicByteMediaStorageService>.Instance);
    }

    [Theory]
    [MemberData(nameof(ValidMediaPayloads))]
    public async Task SavePostMediaAsync_WhenValidMagicBytes_ShouldStoreFileAndReturnExpectedUrl(
        string fileName,
        string contentType,
        byte[] payload,
        MediaType expectedMediaType,
        string expectedBucket)
    {
        // Arrange
        using var stream = new MemoryStream(payload);
        var input = new MediaUploadInput(stream, fileName, contentType, payload.Length);

        // Act
        var result = await _storage.SavePostMediaAsync(input);

        // Assert
        Assert.Equal(expectedMediaType, result.MediaType);
        Assert.StartsWith($"/api/v1/media/{expectedBucket}/", result.UrlPath, StringComparison.Ordinal);

        var storedFileName = result.UrlPath.Split('/').Last();
        var descriptor = _storage.GetMediaFile(expectedBucket, storedFileName);
        Assert.NotNull(descriptor);
        Assert.Equal(contentType, descriptor.ContentType);
        Assert.True(File.Exists(descriptor.PhysicalPath));
    }

    [Fact]
    public async Task SavePostMediaAsync_WhenSvgOrSpoofedExtensionOrExePayload_ShouldThrowValidationException()
    {
        // Arrange: .svg extension
        using var svgStream = new MemoryStream(Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"></svg>"));
        await Assert.ThrowsAsync<ValidationException>(() => _storage.SavePostMediaAsync(
            new MediaUploadInput(svgStream, "attack.svg", "image/svg+xml", svgStream.Length)));

        // Arrange: .jpg extension containing <svg>
        using var spoofedSvgStream = new MemoryStream(Encoding.UTF8.GetBytes("  <svg onload=alert(1)>"));
        await Assert.ThrowsAsync<ValidationException>(() => _storage.SavePostMediaAsync(
            new MediaUploadInput(spoofedSvgStream, "fake.jpg", "image/jpeg", spoofedSvgStream.Length)));

        // Arrange: .jpg extension containing plain text
        using var textStream = new MemoryStream(Encoding.UTF8.GetBytes("hello plain text not jpeg"));
        await Assert.ThrowsAsync<ValidationException>(() => _storage.SavePostMediaAsync(
            new MediaUploadInput(textStream, "text.jpg", "image/jpeg", textStream.Length)));

        // Arrange: .png extension containing Windows PE/EXE header (MZ)
        using var exeStream = new MemoryStream([0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00]);
        await Assert.ThrowsAsync<ValidationException>(() => _storage.SavePostMediaAsync(
            new MediaUploadInput(exeStream, "payload.png", "image/png", exeStream.Length)));

        // Arrange: PNG magic bytes claiming to be .jpg
        using var mismatchedStream = new MemoryStream([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00]);
        await Assert.ThrowsAsync<ValidationException>(() => _storage.SavePostMediaAsync(
            new MediaUploadInput(mismatchedStream, "mismatch.jpg", "image/jpeg", mismatchedStream.Length)));
    }

    [Fact]
    public async Task SaveAvatarAsync_WhenExceedingMaxSize_ShouldThrowPayloadTooLargeException()
    {
        // Arrange: Spoofed small Length, actual stream larger than MaxAvatarSizeBytes
        var oversizedBytes = new byte[MediaConstants.MaxAvatarSizeBytes + 16];
        oversizedBytes[0] = 0xFF;
        oversizedBytes[1] = 0xD8;
        oversizedBytes[2] = 0xFF;

        using var stream = new MemoryStream(oversizedBytes);
        var input = new MediaUploadInput(stream, "avatar.jpg", "image/jpeg", 1024);

        // Act & Assert
        await Assert.ThrowsAsync<PayloadTooLargeException>(() => _storage.SaveAvatarAsync(input));
    }

    [Theory]
    [InlineData("photos", "../appsettings.json")]
    [InlineData("photos", "..\\..\\secret.jpg")]
    [InlineData("invalid_bucket", "0123456789abcdef0123456789abcdef.jpg")]
    [InlineData("photos", "not-a-guid.jpg")]
    [InlineData("photos", "0123456789abcdef0123456789abcdef.svg")]
    public void GetMediaFile_WhenPathTraversalOrInvalidBucketOrName_ShouldReturnNull(
        string bucket,
        string fileName)
    {
        var descriptor = _storage.GetMediaFile(bucket, fileName);
        Assert.Null(descriptor);
    }

    [Theory]
    [MemberData(nameof(ValidAudioPayloads))]
    public async Task SaveAudioAsync_WhenValidMagicBytes_ShouldStoreInAudiosBucketAndReturnDescriptor(
        string fileName,
        string declaredContentType,
        string expectedServedContentType,
        byte[] payload)
    {
        // Arrange
        using var stream = new MemoryStream(payload);
        var input = new MediaUploadInput(stream, fileName, declaredContentType, payload.Length);

        // Act
        var urlPath = await _storage.SaveAudioAsync(input);

        // Assert
        Assert.StartsWith($"/api/v1/media/{MediaConstants.AudiosBucket}/", urlPath, StringComparison.Ordinal);
        var storedFileName = urlPath.Split('/').Last();
        var descriptor = _storage.GetMediaFile(MediaConstants.AudiosBucket, storedFileName);
        Assert.NotNull(descriptor);
        Assert.Equal(expectedServedContentType, descriptor.ContentType);
        Assert.True(File.Exists(descriptor.PhysicalPath));

        _storage.TryDeleteMedia(urlPath);
        Assert.Null(_storage.GetMediaFile(MediaConstants.AudiosBucket, storedFileName));
    }

    [Fact]
    public async Task SaveAudioAsync_WhenSvgOrSpoofedOrInvalidMagicBytes_ShouldThrowValidationException()
    {
        using var svgStream = new MemoryStream(Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"></svg>"));
        await Assert.ThrowsAsync<ValidationException>(() => _storage.SaveAudioAsync(
            new MediaUploadInput(svgStream, "attack.svg", "image/svg+xml", svgStream.Length)));

        using var spoofedMp3 = new MemoryStream(Encoding.UTF8.GetBytes("<svg onload=alert(1)>"));
        await Assert.ThrowsAsync<ValidationException>(() => _storage.SaveAudioAsync(
            new MediaUploadInput(spoofedMp3, "fake.mp3", "audio/mpeg", spoofedMp3.Length)));

        using var wrongWav = new MemoryStream(Encoding.UTF8.GetBytes("RIFF1234NOTWAVE"));
        await Assert.ThrowsAsync<ValidationException>(() => _storage.SaveAudioAsync(
            new MediaUploadInput(wrongWav, "fake.wav", "audio/wav", wrongWav.Length)));

        using var wrongM4a = new MemoryStream([0x00, 0x00, 0x00, 0x18, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00]);
        await Assert.ThrowsAsync<ValidationException>(() => _storage.SaveAudioAsync(
            new MediaUploadInput(wrongM4a, "fake.m4a", "audio/mp4", wrongM4a.Length)));
    }

    [Fact]
    public async Task SaveAudioAsync_WhenExceedingMaxAudioSize_ShouldThrowPayloadTooLargeException()
    {
        var oversizedBytes = new byte[MediaConstants.MaxAudioSizeBytes + 32];
        oversizedBytes[0] = (byte)'I';
        oversizedBytes[1] = (byte)'D';
        oversizedBytes[2] = (byte)'3';

        using var stream = new MemoryStream(oversizedBytes);
        var input = new MediaUploadInput(stream, "huge.mp3", "audio/mpeg", oversizedBytes.Length);

        await Assert.ThrowsAsync<PayloadTooLargeException>(() => _storage.SaveAudioAsync(input));
    }

    public static IEnumerable<object[]> ValidAudioPayloads()
    {
        yield return
        [
            "track-id3.mp3",
            "audio/mpeg",
            "audio/mpeg",
            new byte[] { (byte)'I', (byte)'D', (byte)'3', 0x03, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 }
        ];

        yield return
        [
            "track-sync.mp3",
            "audio/mp3",
            "audio/mpeg",
            new byte[] { 0xFF, 0xFB, 0x90, 0x64, 0x00, 0x00 }
        ];

        yield return
        [
            "track.wav",
            "audio/x-wav",
            "audio/wav",
            new byte[]
            {
                (byte)'R', (byte)'I', (byte)'F', (byte)'F',
                0x24, 0x00, 0x00, 0x00,
                (byte)'W', (byte)'A', (byte)'V', (byte)'E',
                (byte)'f', (byte)'m', (byte)'t', (byte)' '
            }
        ];

        yield return
        [
            "track.m4a",
            "audio/m4a",
            "audio/mp4",
            new byte[]
            {
                0x00, 0x00, 0x00, 0x18,
                (byte)'f', (byte)'t', (byte)'y', (byte)'p',
                (byte)'M', (byte)'4', (byte)'A', (byte)' ',
                0x00, 0x00, 0x00, 0x00
            }
        ];
    }

    public static IEnumerable<object[]> ValidMediaPayloads()
    {
        yield return
        [
            "photo.jpg",
            "image/jpeg",
            new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46 },
            MediaType.Photo,
            MediaConstants.PhotosBucket
        ];

        yield return
        [
            "photo.png",
            "image/png",
            new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00 },
            MediaType.Photo,
            MediaConstants.PhotosBucket
        ];

        yield return
        [
            "photo.webp",
            "image/webp",
            new byte[]
            {
                (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0x24, 0x00, 0x00, 0x00,
                (byte)'W', (byte)'E', (byte)'B', (byte)'P', (byte)'V', (byte)'P', (byte)'8', (byte)' '
            },
            MediaType.Photo,
            MediaConstants.PhotosBucket
        ];

        yield return
        [
            "reel.mp4",
            "video/mp4",
            new byte[]
            {
                0x00, 0x00, 0x00, 0x18,
                (byte)'f', (byte)'t', (byte)'y', (byte)'p',
                (byte)'i', (byte)'s', (byte)'o', (byte)'m',
                0x00, 0x00, 0x02, 0x00
            },
            MediaType.ReelsVideo,
            MediaConstants.VideosBucket
        ];

        yield return
        [
            "reel.webm",
            "video/webm",
            new byte[] { 0x1A, 0x45, 0xDF, 0xA3, 0x9F, 0x42, 0x86, 0x81, 0x01 },
            MediaType.ReelsVideo,
            MediaConstants.VideosBucket
        ];
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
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
