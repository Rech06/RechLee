using RechLee.Domain.Common;

namespace RechLee.Domain.Entities;

/// <summary>
/// Kullanıcının SHA-256 ile özetlenmiş yenileme anahtarını ve token rotasyon ailesini temsil eder.
/// </summary>
public sealed class RefreshToken : BaseEntity
{
    public const int TokenHashMaxLength = 128;

    public Guid UserId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public Guid TokenFamilyId { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public string? ReplacedByTokenHash { get; private set; }

    public bool IsRevoked => RevokedAt.HasValue;

    private RefreshToken()
    {
    }

    public RefreshToken(
        Guid userId,
        string tokenHash,
        Guid tokenFamilyId,
        DateTimeOffset expiresAt,
        DateTimeOffset? createdAt = null,
        Guid? id = null)
        : base(ResolveEntityId(id), createdAt)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException("Kullanıcı kimliği boş olamaz.");
        }

        if (tokenFamilyId == Guid.Empty)
        {
            throw new DomainException("Token ailesi kimliği boş olamaz.");
        }

        var normalizedHash = ValidateRequiredHash(tokenHash, "Token özeti");
        var normalizedExpiresAt = expiresAt.ToUniversalTime();
        if (normalizedExpiresAt <= CreatedAt)
        {
            throw new DomainException("Token son kullanma tarihi oluşturulma tarihinden sonra olmalıdır.");
        }

        UserId = userId;
        TokenHash = normalizedHash;
        TokenFamilyId = tokenFamilyId;
        ExpiresAt = normalizedExpiresAt;
    }

    public bool IsExpired(DateTimeOffset utcNow)
    {
        return utcNow.ToUniversalTime() >= ExpiresAt;
    }

    public bool IsActive(DateTimeOffset utcNow)
    {
        return !IsRevoked && !IsExpired(utcNow);
    }

    public void Revoke(DateTimeOffset utcNow, string? replacedByTokenHash = null)
    {
        if (IsRevoked)
        {
            return;
        }

        var normalizedReplacedBy = ValidateOptionalHash(replacedByTokenHash, "Yeni token özeti");
        var normalizedUtcNow = utcNow.ToUniversalTime();

        RevokedAt = normalizedUtcNow;
        ReplacedByTokenHash = normalizedReplacedBy;
        MarkUpdated(normalizedUtcNow);
    }

    private static string ValidateRequiredHash(string? value, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException($"{fieldName} boş olamaz.");
        }

        var normalized = value.Trim();
        if (normalized.Length > TokenHashMaxLength)
        {
            throw new DomainException($"{fieldName} en fazla {TokenHashMaxLength} karakter olabilir.");
        }

        return normalized;
    }

    private static string? ValidateOptionalHash(string? value, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim();
        if (normalized.Length > TokenHashMaxLength)
        {
            throw new DomainException($"{fieldName} en fazla {TokenHashMaxLength} karakter olabilir.");
        }

        return normalized;
    }
}
