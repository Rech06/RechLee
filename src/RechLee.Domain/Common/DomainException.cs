namespace RechLee.Domain.Common;

/// <summary>
/// Domain iş kuralları ve değişmez (invariant) ihlallerini temsil eden istisna.
/// </summary>
public sealed class DomainException : Exception
{
    public DomainException(string message)
        : base(message)
    {
    }

    public DomainException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
