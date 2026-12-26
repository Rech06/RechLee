namespace RechLee.Application.DTOs.Users;

/// <summary>
/// Arama ve takipçi/takip listeleri için özet kullanıcı bilgisi.
/// </summary>
public sealed record UserSummaryDto(
    Guid Id,
    string UserName,
    string DisplayName,
    string? AvatarUrl,
    bool IsFollowingByMe);
