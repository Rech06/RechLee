namespace RechLee.Application.Abstractions.Identity;

/// <summary>
/// Geçerli HTTP isteğindeki doğrulanmış kullanıcı bağlamına salt okunur erişim sağlar.
/// </summary>
public interface ICurrentUserService
{
    Guid? UserId { get; }

    string? UserName { get; }

    bool IsAuthenticated { get; }

    bool IsInRole(string role);
}
