namespace RechLee.Application.Common.Exceptions;

/// <summary>
/// Benzersizlik veya durum çakışması hatalarını temsil eder (HTTP 409).
/// </summary>
public sealed class ConflictException : AppException
{
    public ConflictException(string message, string errorCode = "RESOURCE_CONFLICT")
        : base(message, errorCode)
    {
    }
}
