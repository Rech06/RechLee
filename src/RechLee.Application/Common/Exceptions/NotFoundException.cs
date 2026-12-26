namespace RechLee.Application.Common.Exceptions;

/// <summary>
/// İstenen kaynağın bulunamadığı durumları temsil eder (HTTP 404).
/// </summary>
public sealed class NotFoundException : AppException
{
    public NotFoundException(string message, string errorCode = "RESOURCE_NOT_FOUND")
        : base(message, errorCode)
    {
    }
}
