using RechLee.Domain.Common;

namespace RechLee.Domain.Entities;

/// <summary>
/// İki kullanıcı arasındaki takip ilişkisini temsil eden hard-delete varlığı.
/// </summary>
public sealed class Follow : BaseEntity
{
    public Guid FollowerId { get; private set; }

    public Guid FollowingId { get; private set; }

    public UserProfile Follower { get; private set; } = null!;

    public UserProfile Following { get; private set; } = null!;

    private Follow()
    {
    }

    public Follow(
        Guid followerId,
        Guid followingId,
        Guid? id = null,
        DateTimeOffset? createdAt = null)
        : base(ResolveEntityId(id), createdAt)
    {
        if (followerId == Guid.Empty)
        {
            throw new DomainException("Takip eden kullanıcı kimliği boş olamaz.");
        }

        if (followingId == Guid.Empty)
        {
            throw new DomainException("Takip edilen kullanıcı kimliği boş olamaz.");
        }

        if (followerId == followingId)
        {
            throw new DomainException("Kullanıcı kendi kendini takip edemez.");
        }

        FollowerId = followerId;
        FollowingId = followingId;
    }
}
