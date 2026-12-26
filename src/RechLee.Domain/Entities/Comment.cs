using RechLee.Domain.Common;

namespace RechLee.Domain.Entities;

/// <summary>
/// Gönderilere eklenen en fazla 1 seviye yanıt derinliğine sahip yorum varlığı.
/// </summary>
public sealed class Comment : SoftDeletableEntity
{
    public const int ContentMaxLength = 1000;

    private readonly List<Comment> _replies = [];

    public Guid PostId { get; private set; }

    public Guid AuthorId { get; private set; }

    public Guid? ParentCommentId { get; private set; }

    public string Content { get; private set; } = string.Empty;

    public Post Post { get; private set; } = null!;

    public UserProfile Author { get; private set; } = null!;

    public Comment? ParentComment { get; private set; }

    public IReadOnlyCollection<Comment> Replies => _replies;

    private Comment()
    {
    }

    public Comment(
        Guid postId,
        Guid authorId,
        string content,
        Comment? parentComment = null,
        Guid? id = null,
        DateTimeOffset? createdAt = null)
        : base(ResolveEntityId(id), createdAt)
    {
        if (postId == Guid.Empty)
        {
            throw new DomainException("Gönderi kimliği boş olamaz.");
        }

        if (authorId == Guid.Empty)
        {
            throw new DomainException("Yorum yazarı boş olamaz.");
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new DomainException("Yorum içeriği boş olamaz.");
        }

        var normalizedContent = content.Trim();
        if (normalizedContent.Length > ContentMaxLength)
        {
            throw new DomainException($"Yorum içeriği en fazla {ContentMaxLength} karakter olabilir.");
        }

        if (parentComment is not null)
        {
            if (parentComment.PostId != postId)
            {
                throw new DomainException("Yanıt yalnızca aynı gönderideki bir yoruma eklenebilir.");
            }

            if (parentComment.IsDeleted)
            {
                throw new DomainException("Silinmiş bir yoruma yanıt eklenemez.");
            }

            if (parentComment.ParentCommentId is not null)
            {
                throw new DomainException("Yorum yanıtları yalnızca 1 seviye derinliğinde olabilir.");
            }

            ParentCommentId = parentComment.Id;
        }

        PostId = postId;
        AuthorId = authorId;
        Content = normalizedContent;
    }
}
