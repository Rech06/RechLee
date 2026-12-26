namespace RechLee.API.Options;

/// <summary>
/// Kimlik doğrulama ve yazma uç noktaları için hız sınırı (rate limit) seçenekleri.
/// </summary>
public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public const string AuthPolicyName = "auth";
    public const string WritePolicyName = "write";

    public int AuthPermitLimit { get; init; } = 30;

    public int AuthWindowSeconds { get; init; } = 60;

    public int WritePermitLimit { get; init; } = 60;

    public int WriteWindowSeconds { get; init; } = 60;
}
