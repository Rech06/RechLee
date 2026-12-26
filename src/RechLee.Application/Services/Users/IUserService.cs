using RechLee.Application.DTOs.Posts;
using RechLee.Application.DTOs.Users;
using RechLee.Domain.Enums;

namespace RechLee.Application.Services.Users;

/// <summary>
/// Kullanıcı arama, profil görüntüleme/güncelleme, avatar ve takip işlemleri sözleşmesi.
/// </summary>
public interface IUserService
{
    Task<CursorPagedResponse<UserSummaryDto>> SearchAsync(
        string? query,
        string? cursor = null,
        int limit = 20,
        CancellationToken cancellationToken = default);

    Task<UserProfileDto> GetByUsernameAsync(
        string username,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResponse<PostDto>> GetUserPostsAsync(
        string username,
        MediaType? mediaType = null,
        string? cursor = null,
        int limit = 15,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResponse<UserSummaryDto>> GetFollowersAsync(
        string username,
        string? cursor = null,
        int limit = 20,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResponse<UserSummaryDto>> GetFollowingAsync(
        string username,
        string? cursor = null,
        int limit = 20,
        CancellationToken cancellationToken = default);

    Task<UserProfileDto> UpdateProfileAsync(
        UpdateProfileRequest request,
        CancellationToken cancellationToken = default);

    Task<UserProfileDto> UpdateAvatarAsync(
        UpdateAvatarRequest request,
        CancellationToken cancellationToken = default);

    Task<FollowStatusDto> FollowAsync(
        Guid targetUserId,
        CancellationToken cancellationToken = default);

    Task<FollowStatusDto> UnfollowAsync(
        Guid targetUserId,
        CancellationToken cancellationToken = default);
}
