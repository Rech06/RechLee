using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;

namespace RechLee.API.Services;

/// <summary>
/// SignalR bağlantılarını doğrulanmış JWT içindeki kullanıcı Guid kimliğiyle eşleştirir.
/// </summary>
public sealed class SubUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        var user = connection.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var rawUserId = user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? user.FindFirstValue(JwtRegisteredClaimNames.Sub);

        return Guid.TryParse(rawUserId, out var userId) && userId != Guid.Empty
            ? userId.ToString()
            : null;
    }
}
