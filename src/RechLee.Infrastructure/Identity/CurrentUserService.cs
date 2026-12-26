using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using RechLee.Application.Abstractions.Identity;

namespace RechLee.Infrastructure.Identity;

/// <summary>
/// HTTP bağlamındaki doğrulanmış JWT taleplerinden geçerli kullanıcı bilgilerini okur.
/// </summary>
public sealed class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        ArgumentNullException.ThrowIfNull(httpContextAccessor);
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid? UserId
    {
        get
        {
            var user = _httpContextAccessor.HttpContext?.User;
            if (user?.Identity?.IsAuthenticated != true)
            {
                return null;
            }

            var rawUserId = user.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? user.FindFirstValue(JwtRegisteredClaimNames.Sub);

            return Guid.TryParse(rawUserId, out var userId) && userId != Guid.Empty
                ? userId
                : null;
        }
    }

    public string? UserName
    {
        get
        {
            var user = _httpContextAccessor.HttpContext?.User;
            if (user?.Identity?.IsAuthenticated != true)
            {
                return null;
            }

            return user.FindFirstValue(ClaimTypes.Name)
                ?? user.FindFirstValue(JwtRegisteredClaimNames.UniqueName);
        }
    }

    public bool IsAuthenticated => UserId.HasValue;

    public bool IsInRole(string role)
    {
        if (string.IsNullOrWhiteSpace(role) || !IsAuthenticated)
        {
            return false;
        }

        return _httpContextAccessor.HttpContext?.User.IsInRole(role) == true;
    }
}
