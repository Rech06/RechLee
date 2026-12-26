using System.Diagnostics;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using RechLee.Application.Common.Exceptions;
using RechLee.Domain.Common;

namespace RechLee.API.Middleware;

/// <summary>
/// Tüm uygulama ve doğrulama istisnalarını merkezi RFC 9457 ProblemDetails formatına dönüştürür.
/// </summary>
public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ProblemDetails problemDetails = exception switch
        {
            ValidationException validationException => BuildValidationProblemDetails(httpContext, validationException),
            UnauthorizedAccessException unauthorizedException => ProblemDetailsHelper.Create(
                httpContext,
                StatusCodes.Status401Unauthorized,
                "Yetkisiz erişim.",
                unauthorizedException.Message,
                "UNAUTHORIZED"),
            ForbiddenException forbiddenException => ProblemDetailsHelper.Create(
                httpContext,
                StatusCodes.Status403Forbidden,
                "Erişim engellendi.",
                forbiddenException.Message,
                forbiddenException.ErrorCode),
            NotFoundException notFoundException => ProblemDetailsHelper.Create(
                httpContext,
                StatusCodes.Status404NotFound,
                "Kaynak bulunamadı.",
                notFoundException.Message,
                notFoundException.ErrorCode),
            ConflictException conflictException => ProblemDetailsHelper.Create(
                httpContext,
                StatusCodes.Status409Conflict,
                "Çakışma hatası.",
                conflictException.Message,
                conflictException.ErrorCode),
            PayloadTooLargeException payloadTooLargeException => ProblemDetailsHelper.Create(
                httpContext,
                StatusCodes.Status413PayloadTooLarge,
                "Dosya boyutu sınırı aşıldı.",
                payloadTooLargeException.Message,
                payloadTooLargeException.ErrorCode),
            BusinessRuleException businessRuleException => ProblemDetailsHelper.Create(
                httpContext,
                StatusCodes.Status422UnprocessableEntity,
                "İş kuralı ihlali.",
                businessRuleException.Message,
                businessRuleException.ErrorCode),
            DomainException domainException => ProblemDetailsHelper.Create(
                httpContext,
                StatusCodes.Status422UnprocessableEntity,
                "Alan kuralı ihlali.",
                domainException.Message,
                "DOMAIN_RULE_VIOLATION"),
            BadHttpRequestException badHttpRequestException => ProblemDetailsHelper.Create(
                httpContext,
                badHttpRequestException.StatusCode,
                badHttpRequestException.StatusCode == StatusCodes.Status413PayloadTooLarge
                    ? "Dosya boyutu sınırı aşıldı."
                    : "Geçersiz HTTP isteği.",
                badHttpRequestException.StatusCode == StatusCodes.Status413PayloadTooLarge
                    ? "İstek gövdesi izin verilen maksimum boyutu aşıyor."
                    : "İstek gövdesi veya başlıkları geçersiz.",
                badHttpRequestException.StatusCode == StatusCodes.Status413PayloadTooLarge
                    ? "PAYLOAD_TOO_LARGE"
                    : "BAD_REQUEST"),
            InvalidDataException invalidDataException => HandleInvalidDataException(httpContext, invalidDataException),
            _ => HandleUnexpectedException(httpContext, exception)
        };

        var statusCode = problemDetails.Status ?? StatusCodes.Status500InternalServerError;
        httpContext.Response.StatusCode = statusCode;

        await httpContext.Response.WriteAsJsonAsync(
            problemDetails,
            problemDetails.GetType(),
            options: null,
            contentType: "application/problem+json",
            cancellationToken: cancellationToken);

        return true;
    }

    private static ValidationProblemDetails BuildValidationProblemDetails(
        HttpContext httpContext,
        ValidationException exception)
    {
        var errors = exception.Errors
            .GroupBy(
                failure => string.IsNullOrWhiteSpace(failure.PropertyName) ? "General" : failure.PropertyName,
                StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.Select(failure => failure.ErrorMessage).Distinct().ToArray(),
                StringComparer.Ordinal);

        if (errors.Count == 0)
        {
            errors["General"] = [exception.Message];
        }

        return ProblemDetailsHelper.CreateValidation(httpContext, errors);
    }

    private static ProblemDetails HandleInvalidDataException(
        HttpContext httpContext,
        InvalidDataException exception)
    {
        return exception.Message.Contains("length limit", StringComparison.OrdinalIgnoreCase)
            ? ProblemDetailsHelper.CreatePayloadTooLarge(httpContext)
            : ProblemDetailsHelper.CreateInvalidMultipart(httpContext);
    }

    private ProblemDetails HandleUnexpectedException(HttpContext httpContext, Exception exception)
    {
        var traceId = Activity.Current?.Id ?? httpContext.TraceIdentifier;
        _logger.LogError(exception, "Unhandled exception occurred. TraceId: {TraceId}", traceId);

        return ProblemDetailsHelper.Create(
            httpContext,
            StatusCodes.Status500InternalServerError,
            "Sunucu hatası.",
            "Beklenmeyen bir sunucu hatası oluştu.",
            "INTERNAL_SERVER_ERROR");
    }
}
