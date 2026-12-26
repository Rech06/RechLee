namespace RechLee.Application.DTOs.Users;

/// <summary>
/// Takip veya takipten çıkma işlemi sonrası güncel takip durumu.
/// </summary>
public sealed record FollowStatusDto(
    Guid TargetUserId,
    bool IsFollowing,
    int FollowerCount);
