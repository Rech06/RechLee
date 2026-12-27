using RechLee.Domain.Common;

namespace RechLee.Domain.Entities;

/// <summary>
/// İki kullanıcı arasındaki kanonik sıralı doğrudan mesajlaşma (DM) sohbet varlığı.
/// </summary>
public sealed class Conversation : BaseEntity
{
    public const int LastMessagePreviewMaxLength = 200;

    private readonly List<Message> _messages = [];

    public Guid ParticipantOneId { get; private set; }

    public Guid ParticipantTwoId { get; private set; }

    public DateTimeOffset? LastMessageAt { get; private set; }

    public string? LastMessagePreview { get; private set; }

    public UserProfile ParticipantOne { get; private set; } = null!;

    public UserProfile ParticipantTwo { get; private set; } = null!;

    public IReadOnlyCollection<Message> Messages => _messages;

    private Conversation()
    {
    }

    public Conversation(
        Guid userAId,
        Guid userBId,
        Guid? id = null,
        DateTimeOffset? createdAt = null)
        : base(ResolveEntityId(id), createdAt)
    {
        var (participantOneId, participantTwoId) = NormalizeParticipants(userAId, userBId);
        ParticipantOneId = participantOneId;
        ParticipantTwoId = participantTwoId;
    }

    /// <summary>
    /// İki katılımcı kimliğini kanonik sıraya (ParticipantOneId &lt; ParticipantTwoId) sokar.
    /// </summary>
    public static (Guid ParticipantOneId, Guid ParticipantTwoId) NormalizeParticipants(Guid userAId, Guid userBId)
    {
        if (userAId == Guid.Empty || userBId == Guid.Empty)
        {
            throw new DomainException("Sohbet katılımcıları boş olamaz.");
        }

        if (userAId == userBId)
        {
            throw new DomainException("Kullanıcı kendisiyle sohbet başlatamaz.");
        }

        return userAId.CompareTo(userBId) < 0
            ? (userAId, userBId)
            : (userBId, userAId);
    }

    public bool IsParticipant(Guid userId)
    {
        return userId != Guid.Empty && (ParticipantOneId == userId || ParticipantTwoId == userId);
    }

    public Guid GetOtherParticipantId(Guid userId)
    {
        if (ParticipantOneId == userId)
        {
            return ParticipantTwoId;
        }

        if (ParticipantTwoId == userId)
        {
            return ParticipantOneId;
        }

        throw new DomainException("Belirtilen kullanıcı bu sohbetin katılımcısı değildir.");
    }

    public void UpdateLastMessage(string content, DateTimeOffset utcNow)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new DomainException("Mesaj önizlemesi boş olamaz.");
        }

        var normalized = content.Trim();
        if (normalized.Length > LastMessagePreviewMaxLength)
        {
            normalized = normalized[..LastMessagePreviewMaxLength];
        }

        var normalizedUtc = utcNow.ToUniversalTime();
        LastMessagePreview = normalized;
        LastMessageAt = normalizedUtc;
        MarkUpdated(normalizedUtc);
    }
}
