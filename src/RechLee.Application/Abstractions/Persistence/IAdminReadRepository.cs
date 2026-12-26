using RechLee.Application.DTOs.Admin;

namespace RechLee.Application.Abstractions.Persistence;

/// <summary>
/// Yönetim paneli sistem özeti sorgu sözleşmesi.
/// </summary>
public interface IAdminReadRepository
{
    Task<AdminOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default);
}
