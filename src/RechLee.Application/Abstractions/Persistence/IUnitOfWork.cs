namespace RechLee.Application.Abstractions.Persistence;

/// <summary>
/// Veritabanı değişikliklerini atomik olarak kalıcı hale getiren iş birimi sözleşmesi.
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
