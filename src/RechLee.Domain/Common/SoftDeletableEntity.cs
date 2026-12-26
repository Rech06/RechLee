namespace RechLee.Domain.Common;

/// <summary>
/// Idempotent soft delete desteğine sahip temel Domain varlığı.
/// </summary>
public abstract class SoftDeletableEntity : BaseEntity, ISoftDeletable
{
    public bool IsDeleted { get; protected set; }

    public DateTimeOffset? DeletedAt { get; protected set; }

    protected SoftDeletableEntity()
    {
    }

    protected SoftDeletableEntity(Guid id, DateTimeOffset? createdAt = null)
        : base(id, createdAt)
    {
    }

    public void SoftDelete(DateTimeOffset utcNow)
    {
        if (IsDeleted)
        {
            return;
        }

        var normalizedUtc = utcNow.ToUniversalTime();
        IsDeleted = true;
        DeletedAt = normalizedUtc;
        MarkUpdated(normalizedUtc);
    }
}
