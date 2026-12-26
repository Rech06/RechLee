using RechLee.Domain.Entities;

namespace RechLee.Application.Abstractions.Persistence;

/// <summary>
/// RefreshToken kalıcılık ve aile iptali sözleşmesi.
/// </summary>
public interface IRefreshTokenRepository
{
    Task<RefreshToken?> GetByTokenHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        RefreshToken refreshToken,
        CancellationToken cancellationToken = default);

    Task RevokeFamilyAsync(
        Guid tokenFamilyId,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken = default);
}
