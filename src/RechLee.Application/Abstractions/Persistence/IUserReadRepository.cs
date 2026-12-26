using RechLee.Application.DTOs.Posts;
using RechLee.Application.DTOs.Users;

namespace RechLee.Application.Abstractions.Persistence;

/// <summary>
/// Kullanıcı profili, arama ve takipçi/takip listeleri için salt okunur sorgu sözleşmesi.
/// </summary>
public interface IUserReadRepository
{
    Task<CursorPagedResponse<UserSummaryDto>> SearchAsync(
        string? query,
        Guid? currentUserId,
        DateTimeOffset? cursorCreatedAt,
        Guid? cursorId,
        int limit,
        CancellationToken cancellationToken = default);

    Task<UserProfileDto?> GetProfileByUsernameAsync(
        string userName,
        Guid? currentUserId,
        CancellationToken cancellationToken = default);

    Task<UserProfileDto?> GetProfileByIdAsync(
        Guid userId,
        Guid? currentUserId,
        CancellationToken cancellationToken = default);

    Task<Guid?> GetUserIdByUsernameAsync(
        string userName,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResponse<UserSummaryDto>> GetFollowersAsync(
        Guid targetUserId,
        Guid? currentUserId,
        DateTimeOffset? cursorCreatedAt,
        Guid? cursorId,
        int limit,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResponse<UserSummaryDto>> GetFollowingAsync(
        Guid targetUserId,
        Guid? currentUserId,
        DateTimeOffset? cursorCreatedAt,
        Guid? cursorId,
        int limit,
        CancellationToken cancellationToken = default);
}
