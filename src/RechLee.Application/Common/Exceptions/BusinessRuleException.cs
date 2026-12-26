namespace RechLee.Application.Common.Exceptions;

/// <summary>
/// İş kuralı ihlallerini temsil eder (HTTP 422).
/// </summary>
public sealed class BusinessRuleException : AppException
{
    public BusinessRuleException(string message, string errorCode = "BUSINESS_RULE_VIOLATION")
        : base(message, errorCode)
    {
    }
}
