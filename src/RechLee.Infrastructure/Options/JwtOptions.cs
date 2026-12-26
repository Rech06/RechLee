namespace RechLee.Infrastructure.Options;

/// <summary>
/// JWT Access Token ve Refresh Token üretim/doğrulama ayarları.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Key { get; init; } = string.Empty;

    public string Issuer { get; init; } = "RechLee.API";

    public string Audience { get; init; } = "RechLee.Client";

    public int AccessTokenExpirationMinutes { get; init; } = 15;

    public int RefreshTokenExpirationDays { get; init; } = 7;
}
