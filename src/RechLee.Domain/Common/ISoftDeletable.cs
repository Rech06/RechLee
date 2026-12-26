namespace RechLee.Domain.Common;

/// <summary>
/// Kalıcı silme yerine yumuşak silme (soft delete) uygulayan varlık sözleşmesi.
/// </summary>
public interface ISoftDeletable
{
    bool IsDeleted { get; }

    DateTimeOffset? DeletedAt { get; }

    void SoftDelete(DateTimeOffset utcNow);
}
