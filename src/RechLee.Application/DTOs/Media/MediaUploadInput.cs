namespace RechLee.Application.DTOs.Media;

/// <summary>
/// HTTP multipart yükleme akışını Application katmanına taşıyan soyut dosya girdisi.
/// </summary>
public sealed record MediaUploadInput(
    Stream Content,
    string FileName,
    string ContentType,
    long Length);
