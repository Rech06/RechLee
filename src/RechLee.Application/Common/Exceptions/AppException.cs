namespace RechLee.Application.Common.Exceptions;

/// <summary>
/// Uygulama katmanındaki tüm kontrollü iş/yetki/kaynak hataları için ortak temel istisna.
/// </summary>
public abstract class AppException : Exception
{
    public string ErrorCode { get; }

    protected AppException(string message, string errorCode)
        : base(message)
    {
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? "APP_ERROR" : errorCode;
    }

    protected AppException(string message, string errorCode, Exception innerException)
        : base(message, innerException)
    {
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? "APP_ERROR" : errorCode;
    }
}
