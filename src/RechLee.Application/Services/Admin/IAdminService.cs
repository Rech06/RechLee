using RechLee.Application.DTOs.Admin;

namespace RechLee.Application.Services.Admin;

/// <summary>
/// Yönetim paneli istatistik ve moderasyon işlemleri sözleşmesi.
/// </summary>
public interface IAdminService
{
    Task<AdminOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default);

    Task DeletePostAsync(
        Guid postId,
        CancellationToken cancellationToken = default);
}
