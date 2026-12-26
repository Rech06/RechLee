using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RechLee.Domain.Entities;
using RechLee.Infrastructure.Identity;

namespace RechLee.Infrastructure.Persistence.Configurations;

/// <summary>
/// AppUser ile UserProfile arasındaki ortak Guid birincil anahtar 1-1 ilişkisini yapılandırır.
/// </summary>
public sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.HasOne(user => user.UserProfile)
            .WithOne()
            .HasForeignKey<UserProfile>(profile => profile.Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
