using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace RechLee.API.Middleware;

internal static class ProblemDetailsHelper
{
    public static ProblemDetails Create(
        HttpContext httpContext,
        int statusCode,
        string title,
        string detail,
        string errorCode)
    {
        var problemDetails = new ProblemDetails
        {
            Type = ResolveRfcType(statusCode),
            Title = title,
            Status = statusCode,
            Detail = detail,
            Instance = httpContext.Request.Path
        };

        ApplyStandardExtensions(problemDetails, httpContext, errorCode);
        return problemDetails;
    }

    public static ValidationProblemDetails CreateValidation(
        HttpContext httpContext,
        IDictionary<string, string[]> errors,
        string detail = "Bir veya daha fazla doğrulama hatası oluştu.")
    {
        var problemDetails = new ValidationProblemDetails(errors)
        {
            Type = ResolveRfcType(StatusCodes.Status400BadRequest),
            Title = "Doğrulama hatası.",
            Status = StatusCodes.Status400BadRequest,
            Detail = detail,
            Instance = httpContext.Request.Path
        };

        ApplyStandardExtensions(problemDetails, httpContext, "VALIDATION_ERROR");
        return problemDetails;
    }

    public static ValidationProblemDetails CreateValidation(
        HttpContext httpContext,
        ModelStateDictionary modelState)
    {
        var problemDetails = new ValidationProblemDetails(modelState)
        {
            Type = ResolveRfcType(StatusCodes.Status400BadRequest),
            Title = "Doğrulama hatası.",
            Status = StatusCodes.Status400BadRequest,
            Detail = "İstek verileri geçersiz veya eksik.",
            Instance = httpContext.Request.Path
        };

        ApplyStandardExtensions(problemDetails, httpContext, "VALIDATION_ERROR");
        return problemDetails;
    }

    public static ProblemDetails CreatePayloadTooLarge(
        HttpContext httpContext,
        string detail = "Yüklenen dosya izin verilen maksimum multipart boyut sınırını aşıyor.")
    {
        return Create(
            httpContext,
            StatusCodes.Status413PayloadTooLarge,
            "Dosya boyutu sınırı aşıldı.",
            detail,
            "PAYLOAD_TOO_LARGE");
    }

    public static ProblemDetails CreateInvalidMultipart(HttpContext httpContext)
    {
        return Create(
            httpContext,
            StatusCodes.Status400BadRequest,
            "Geçersiz multipart isteği.",
            "Yüklenen form verisi bozuk veya geçersiz.",
            "INVALID_MULTIPART_REQUEST");
    }

    private static void ApplyStandardExtensions(
        ProblemDetails problemDetails,
        HttpContext httpContext,
        string errorCode)
    {
        problemDetails.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;
        problemDetails.Extensions["errorCode"] = errorCode;
    }

    private static string ResolveRfcType(int statusCode)
    {
        return statusCode switch
        {
            StatusCodes.Status400BadRequest => "https://tools.ietf.org/html/rfc9110#section-15.5.1",
            StatusCodes.Status401Unauthorized => "https://tools.ietf.org/html/rfc9110#section-15.5.2",
            StatusCodes.Status403Forbidden => "https://tools.ietf.org/html/rfc9110#section-15.5.4",
            StatusCodes.Status404NotFound => "https://tools.ietf.org/html/rfc9110#section-15.5.5",
            StatusCodes.Status409Conflict => "https://tools.ietf.org/html/rfc9110#section-15.5.10",
            StatusCodes.Status413PayloadTooLarge => "https://tools.ietf.org/html/rfc9110#section-15.5.14",
            StatusCodes.Status422UnprocessableEntity => "https://tools.ietf.org/html/rfc9110#section-15.5.21",
            StatusCodes.Status429TooManyRequests => "https://tools.ietf.org/html/rfc6585#section-4",
            _ => "https://tools.ietf.org/html/rfc9110#section-15.6.1"
        };
    }
}
