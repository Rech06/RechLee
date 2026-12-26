namespace RechLee.Application.Common.Exceptions;

/// <summary>
/// Kullanıcının kimliği doğrulanmış olsa bile işlem yetkisinin bulunmadığı durumları temsil eder (HTTP 403).
/// </summary>
public sealed class ForbiddenException : AppException
{
    public ForbiddenException(string message, string errorCode = "FORBIDDEN_ACTION")
        : base(message, errorCode)
    {
    }
}
