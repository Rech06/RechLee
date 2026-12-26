namespace RechLee.API.Options;

/// <summary>
/// İzin verilen CORS köken adreslerini yapılandırır.
/// </summary>
public sealed class CorsOptions
{
    public const string SectionName = "Cors";
    public const string PolicyName = "FrontendPolicy";

    public string[] AllowedOrigins { get; init; } = ["http://localhost:3000"];
}
