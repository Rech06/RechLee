using RechLee.Domain.Common;

namespace RechLee.Domain.Entities;

/// <summary>
/// Bir kullanıcının bir gönderiye verdiği beğeniyi temsil eden hard-delete varlığı.
/// </summary>
public sealed class Like : BaseEntity
{
    public Guid PostId { get; private set; }

    public Guid UserId { get; private set; }

    public Post Post { get; private set; } = null!;

    public UserProfile User { get; private set; } = null!;

    private Like()
    {
    }

    public Like(
        Guid postId,
        Guid userId,
        Guid? id = null,
        DateTimeOffset? createdAt = null)
        : base(ResolveEntityId(id), createdAt)
    {
        if (postId == Guid.Empty)
        {
            throw new DomainException("Gönderi kimliği boş olamaz.");
        }

        if (userId == Guid.Empty)
        {
            throw new DomainException("Kullanıcı kimliği boş olamaz.");
        }

        PostId = postId;
        UserId = userId;
    }
}
