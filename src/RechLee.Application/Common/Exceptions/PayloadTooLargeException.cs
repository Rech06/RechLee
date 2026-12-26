namespace RechLee.Application.Common.Exceptions;

/// <summary>
/// Yüklenen dosya boyutunun izin verilen üst sınırı aştığı durumları temsil eder (HTTP 413).
/// </summary>
public sealed class PayloadTooLargeException : AppException
{
    public PayloadTooLargeException(string message, string errorCode = "PAYLOAD_TOO_LARGE")
        : base(message, errorCode)
    {
    }
}
