using RechLee.Application.DTOs.Auth;

namespace RechLee.Application.Services.Auth;

/// <summary>
/// Kimlik doğrulama, kayıt, token yenileme ve oturum kapatma kullanım durumları.
/// </summary>
public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default);

    Task<AuthResponse> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default);

    Task<AuthResponse> RefreshAsync(
        RefreshTokenRequest request,
        CancellationToken cancellationToken = default);

    Task LogoutAsync(
        LogoutRequest request,
        CancellationToken cancellationToken = default);

    Task<AuthUserDto> GetCurrentUserAsync(
        CancellationToken cancellationToken = default);
}
