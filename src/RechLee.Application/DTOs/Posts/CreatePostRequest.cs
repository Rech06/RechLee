using RechLee.Application.DTOs.Media;

namespace RechLee.Application.DTOs.Posts;

/// <summary>
/// Yeni fotoğraf veya Reels videosu paylaşma isteği.
/// </summary>
public sealed record CreatePostRequest(
    MediaUploadInput File,
    MediaUploadInput? Thumbnail,
    string? Caption,
    int? DurationSeconds,
    MediaUploadInput? AudioFile = null,
    string? AudioUrl = null);
