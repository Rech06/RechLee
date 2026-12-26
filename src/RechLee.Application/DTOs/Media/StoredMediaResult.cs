using RechLee.Domain.Enums;

namespace RechLee.Application.DTOs.Media;

/// <summary>
/// Depolamaya kaydedilen medya dosyasının göreli URL yolu ve algılanan türü.
/// </summary>
public sealed record StoredMediaResult(
    string UrlPath,
    MediaType MediaType);
