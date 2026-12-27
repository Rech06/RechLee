using RechLee.Domain.Common;
using RechLee.Domain.Enums;

namespace RechLee.Domain.Entities;

/// <summary>
/// Kısa dikey Reels videosu veya fotoğraf içeren kullanıcı gönderisi.
/// </summary>
public sealed class Post : SoftDeletableEntity
{
    public const int MediaUrlMaxLength = 500;
    public const int ThumbnailUrlMaxLength = 500;
    public const int AudioUrlMaxLength = 500;
    public const int CaptionMaxLength = 2200;
    public const int MaxReelsDurationSeconds = 180;

    private readonly List<Like> _likes = [];
    private readonly List<Comment> _comments = [];

    public Guid AuthorId { get; private set; }

    public UserProfile Author { get; private set; } = null!;

    public MediaType MediaType { get; private set; }

    public string MediaUrl { get; private set; } = string.Empty;

    public string? ThumbnailUrl { get; private set; }

    public string? AudioUrl { get; private set; }

    public string? Caption { get; private set; }

    public int? DurationSeconds { get; private set; }

    public int LikeCount { get; private set; }

    public int CommentCount { get; private set; }

    public IReadOnlyCollection<Like> Likes => _likes;

    public IReadOnlyCollection<Comment> Comments => _comments;

    private Post()
    {
    }

    public Post(
        Guid authorId,
        MediaType mediaType,
        string mediaUrl,
        string? thumbnailUrl = null,
        string? caption = null,
        int? durationSeconds = null,
        Guid? id = null,
        DateTimeOffset? createdAt = null,
        string? audioUrl = null)
        : base(ResolveEntityId(id), createdAt)
    {
        if (authorId == Guid.Empty)
        {
            throw new DomainException("Gönderi sahibi boş olamaz.");
        }

        if (!Enum.IsDefined(mediaType))
        {
            throw new DomainException("Geçersiz medya türü.");
        }

        var validatedMediaUrl = ValidateRequiredUrl(mediaUrl, MediaUrlMaxLength, "Medya URL");
        var validatedCaption = ValidateCaption(caption);
        var validatedAudioUrl = ValidateOptionalUrl(audioUrl, AudioUrlMaxLength, "Ses URL");
        string? validatedThumbnailUrl;

        if (mediaType == MediaType.ReelsVideo)
        {
            validatedThumbnailUrl = ValidateRequiredUrl(thumbnailUrl, ThumbnailUrlMaxLength, "Thumbnail URL");

            if (!durationSeconds.HasValue || durationSeconds.Value <= 0 || durationSeconds.Value > MaxReelsDurationSeconds)
            {
                throw new DomainException(
                    $"Reels video süresi 1 ile {MaxReelsDurationSeconds} saniye arasında olmalıdır.");
            }
        }
        else
        {
            if (durationSeconds.HasValue)
            {
                throw new DomainException("Fotoğraf gönderilerinde video süresi belirtilemez.");
            }

            validatedThumbnailUrl = ValidateOptionalUrl(thumbnailUrl, ThumbnailUrlMaxLength, "Thumbnail URL");
        }

        AuthorId = authorId;
        MediaType = mediaType;
        MediaUrl = validatedMediaUrl;
        ThumbnailUrl = validatedThumbnailUrl;
        AudioUrl = validatedAudioUrl;
        Caption = validatedCaption;
        DurationSeconds = durationSeconds;
        LikeCount = 0;
        CommentCount = 0;
    }

    public void UpdateCaption(string? caption, DateTimeOffset? utcNow = null)
    {
        Caption = ValidateCaption(caption);
        MarkUpdated(utcNow);
    }

    public void IncrementLikeCount()
    {
        LikeCount++;
    }

    public void DecrementLikeCount()
    {
        if (LikeCount <= 0)
        {
            throw new DomainException("Beğeni sayısı sıfırın altına düşemez.");
        }

        LikeCount--;
    }

    public void IncrementCommentCount()
    {
        CommentCount++;
    }

    public void DecrementCommentCount()
    {
        if (CommentCount <= 0)
        {
            throw new DomainException("Yorum sayısı sıfırın altına düşemez.");
        }

        CommentCount--;
    }

    private static string ValidateRequiredUrl(string? value, int maxLength, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException($"{fieldName} boş olamaz.");
        }

        var normalized = value.Trim();
        if (normalized.Length > maxLength)
        {
            throw new DomainException($"{fieldName} en fazla {maxLength} karakter olabilir.");
        }

        return normalized;
    }

    private static string? ValidateOptionalUrl(string? value, int maxLength, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim();
        if (normalized.Length > maxLength)
        {
            throw new DomainException($"{fieldName} en fazla {maxLength} karakter olabilir.");
        }

        return normalized;
    }

    private static string? ValidateCaption(string? caption)
    {
        if (string.IsNullOrWhiteSpace(caption))
        {
            return null;
        }

        var normalized = caption.Trim();
        if (normalized.Length > CaptionMaxLength)
        {
            throw new DomainException($"Açıklama en fazla {CaptionMaxLength} karakter olabilir.");
        }

        return normalized;
    }
}
