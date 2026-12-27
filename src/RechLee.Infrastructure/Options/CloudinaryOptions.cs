namespace RechLee.Infrastructure.Options;

/// <summary>
/// Kalıcı medya depolama için Cloudinary yapılandırma ayarlarını tanımlar.
/// </summary>
public sealed class CloudinaryOptions
{
    public const string SectionName = "Cloudinary";

    public string CloudName { get; init; } = string.Empty;

    public string ApiKey { get; init; } = string.Empty;

    public string ApiSecret { get; init; } = string.Empty;

    public string RootFolder { get; init; } = "rechlee";
}
