namespace RechLee.Application.DTOs.Media;

/// <summary>
/// Güvenli medya sunumu için fiziksel dosya ve içerik türü tanımlayıcısı.
/// </summary>
public sealed record MediaFileDescriptor(
    string PhysicalPath,
    string ContentType,
    string DownloadName);
