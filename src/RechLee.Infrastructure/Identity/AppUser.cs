using Microsoft.AspNetCore.Identity;
using RechLee.Domain.Entities;

namespace RechLee.Infrastructure.Identity;

/// <summary>
/// ASP.NET Core Identity kullanıcısı; ortak Guid PK üzerinden UserProfile ile 1-1 eşleşir.
/// </summary>
public sealed class AppUser : IdentityUser<Guid>
{
    public UserProfile? UserProfile { get; set; }
}
