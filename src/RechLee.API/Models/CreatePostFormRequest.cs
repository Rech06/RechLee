namespace RechLee.API.Models;

/// <summary>
/// Multipart gönderi yükleme form isteği.
/// </summary>
public sealed class CreatePostFormRequest
{
    public IFormFile? File { get; set; }

    public IFormFile? Thumbnail { get; set; }

    public string? Caption { get; set; }

    public int? DurationSeconds { get; set; }

    public IFormFile? AudioFile { get; set; }

    public string? AudioUrl { get; set; }
}
