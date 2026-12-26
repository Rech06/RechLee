namespace RechLee.Application.Abstractions.Persistence;

/// <summary>
/// İlişkisel veritabanında atomik işlem (transaction) yönetimi sağlar.
/// </summary>
public interface IDatabaseTransactionManager
{
    Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken = default);

    Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default);
}
