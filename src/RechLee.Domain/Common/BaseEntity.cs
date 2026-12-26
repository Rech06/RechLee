namespace RechLee.Domain.Common;

/// <summary>
/// Tüm Domain varlıkları için ortak kimlik ve UTC denetim zaman damgalarını sağlar.
/// </summary>
public abstract class BaseEntity
{
    public Guid Id { get; protected set; }

    public DateTimeOffset CreatedAt { get; protected set; }

    public DateTimeOffset? UpdatedAt { get; protected set; }

    protected BaseEntity()
    {
    }

    protected BaseEntity(Guid id, DateTimeOffset? createdAt = null)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("Varlık kimliği boş olamaz.");
        }

        Id = id;
        CreatedAt = (createdAt ?? DateTimeOffset.UtcNow).ToUniversalTime();
    }

    protected static Guid ResolveEntityId(Guid? id)
    {
        if (id.HasValue && id.Value == Guid.Empty)
        {
            throw new DomainException("Varlık kimliği boş olamaz.");
        }

        return id ?? Guid.NewGuid();
    }

    protected void MarkUpdated(DateTimeOffset? utcNow = null)
    {
        UpdatedAt = (utcNow ?? DateTimeOffset.UtcNow).ToUniversalTime();
    }
}
