namespace RechLee.Infrastructure.Persistence.Seed;

/// <summary>
/// Başlangıç verisi (seed) yapılandırma seçenekleri; gizli bilgiler dış yapılandırmadan okunur.
/// </summary>
public sealed class SeedOptions
{
    public const string SectionName = "SeedData";

    public string AdminEmail { get; init; } = string.Empty;

    public string AdminUserName { get; init; } = string.Empty;

    public string AdminPassword { get; init; } = string.Empty;

    public string UserEmail { get; init; } = string.Empty;

    public string UserUserName { get; init; } = string.Empty;

    public string UserPassword { get; init; } = string.Empty;
}
