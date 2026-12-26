using RechLee.Domain.Common;

namespace RechLee.Domain.Entities;

/// <summary>
/// Identity kullanıcısıyla ortak Guid birincil anahtar paylaşan sosyal medya kullanıcı profili.
/// </summary>
public sealed class UserProfile : SoftDeletableEntity
{
    public const int UserNameMaxLength = 50;
    public const int DisplayNameMaxLength = 100;
    public const int BioMaxLength = 500;
    public const int AvatarUrlMaxLength = 500;

    private readonly List<Post> _posts = [];
    private readonly List<Like> _likes = [];
    private readonly List<Comment> _comments = [];
    private readonly List<Follow> _followers = [];
    private readonly List<Follow> _following = [];

    public string UserName { get; private set; } = string.Empty;

    public string DisplayName { get; private set; } = string.Empty;

    public string? Bio { get; private set; }

    public string? AvatarUrl { get; private set; }

    public int FollowerCount { get; private set; }

    public int FollowingCount { get; private set; }

    public IReadOnlyCollection<Post> Posts => _posts;

    public IReadOnlyCollection<Like> Likes => _likes;

    public IReadOnlyCollection<Comment> Comments => _comments;

    public IReadOnlyCollection<Follow> Followers => _followers;

    public IReadOnlyCollection<Follow> Following => _following;

    private UserProfile()
    {
    }

    public UserProfile(
        Guid id,
        string userName,
        string displayName,
        string? bio = null,
        string? avatarUrl = null,
        DateTimeOffset? createdAt = null)
        : base(id, createdAt)
    {
        UserName = ValidateRequiredText(userName, UserNameMaxLength, "Kullanıcı adı");
        DisplayName = ValidateRequiredText(displayName, DisplayNameMaxLength, "Görünen ad");
        Bio = ValidateOptionalText(bio, BioMaxLength, "Biyografi");
        AvatarUrl = ValidateOptionalText(avatarUrl, AvatarUrlMaxLength, "Avatar URL");
        FollowerCount = 0;
        FollowingCount = 0;
    }

    public void UpdateUserName(string userName, DateTimeOffset? utcNow = null)
    {
        UserName = ValidateRequiredText(userName, UserNameMaxLength, "Kullanıcı adı");
        MarkUpdated(utcNow);
    }

    public void UpdateProfile(string displayName, string? bio, DateTimeOffset? utcNow = null)
    {
        DisplayName = ValidateRequiredText(displayName, DisplayNameMaxLength, "Görünen ad");
        Bio = ValidateOptionalText(bio, BioMaxLength, "Biyografi");
        MarkUpdated(utcNow);
    }

    public void UpdateAvatar(string? avatarUrl, DateTimeOffset? utcNow = null)
    {
        AvatarUrl = ValidateOptionalText(avatarUrl, AvatarUrlMaxLength, "Avatar URL");
        MarkUpdated(utcNow);
    }

    public void IncrementFollowerCount()
    {
        FollowerCount++;
    }

    public void DecrementFollowerCount()
    {
        if (FollowerCount <= 0)
        {
            throw new DomainException("Takipçi sayısı sıfırın altına düşemez.");
        }

        FollowerCount--;
    }

    public void IncrementFollowingCount()
    {
        FollowingCount++;
    }

    public void DecrementFollowingCount()
    {
        if (FollowingCount <= 0)
        {
            throw new DomainException("Takip edilen sayısı sıfırın altına düşemez.");
        }

        FollowingCount--;
    }

    private static string ValidateRequiredText(string value, int maxLength, string fieldName)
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

    private static string? ValidateOptionalText(string? value, int maxLength, string fieldName)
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
}
