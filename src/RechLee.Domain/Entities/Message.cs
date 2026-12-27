using RechLee.Domain.Common;

namespace RechLee.Domain.Entities;

/// <summary>
/// İki kullanıcı arasındaki doğrudan mesaj (DM) varlığı.
/// </summary>
public sealed class Message : SoftDeletableEntity
{
    public const int ContentMaxLength = 2000;

    public Guid ConversationId { get; private set; }

    public Guid SenderId { get; private set; }

    public Guid RecipientId { get; private set; }

    public string Content { get; private set; } = string.Empty;

    public bool IsRead { get; private set; }

    public DateTimeOffset? ReadAt { get; private set; }

    public Conversation Conversation { get; private set; } = null!;

    public UserProfile Sender { get; private set; } = null!;

    public UserProfile Recipient { get; private set; } = null!;

    private Message()
    {
    }

    public Message(
        Guid conversationId,
        Guid senderId,
        Guid recipientId,
        string content,
        Guid? id = null,
        DateTimeOffset? createdAt = null)
        : base(ResolveEntityId(id), createdAt)
    {
        if (conversationId == Guid.Empty)
        {
            throw new DomainException("Sohbet kimliği boş olamaz.");
        }

        if (senderId == Guid.Empty)
        {
            throw new DomainException("Gönderen kimliği boş olamaz.");
        }

        if (recipientId == Guid.Empty)
        {
            throw new DomainException("Alıcı kimliği boş olamaz.");
        }

        if (senderId == recipientId)
        {
            throw new DomainException("Kullanıcı kendisine mesaj gönderemez.");
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new DomainException("Mesaj içeriği boş olamaz.");
        }

        var normalizedContent = content.Trim();
        if (normalizedContent.Length > ContentMaxLength)
        {
            throw new DomainException($"Mesaj içeriği en fazla {ContentMaxLength} karakter olabilir.");
        }

        ConversationId = conversationId;
        SenderId = senderId;
        RecipientId = recipientId;
        Content = normalizedContent;
        IsRead = false;
        ReadAt = null;
    }

    public void MarkAsRead(DateTimeOffset utcNow)
    {
        if (IsRead)
        {
            return;
        }

        var normalizedUtc = utcNow.ToUniversalTime();
        IsRead = true;
        ReadAt = normalizedUtc;
        MarkUpdated(normalizedUtc);
    }
}
