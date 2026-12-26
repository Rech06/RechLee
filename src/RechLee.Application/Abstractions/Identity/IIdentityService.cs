using RechLee.Application.DTOs.Auth;

namespace RechLee.Application.Abstractions.Identity;

/// <summary>
/// ASP.NET Core Identity kullanıcı kaydı, parola/lockout doğrulaması ve kullanıcı adı senkronizasyonu sözleşmesi.
/// </summary>
public interface IIdentityService
{
    Task<AuthUserDto> RegisterAsync(
        string userName,
        string email,
        string displayName,
        string password,
        CancellationToken cancellationToken = default);

    Task<AuthUserDto> ValidateCredentialsAsync(
        string emailOrUserName,
        string password,
        CancellationToken cancellationToken = default);

    Task<AuthUserDto?> GetUserByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task UpdateUserNameAsync(
        Guid userId,
        string newUserName,
        CancellationToken cancellationToken = default);
}
