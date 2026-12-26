using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RechLee.Domain.Entities;
using RechLee.Infrastructure.Identity;

namespace RechLee.Infrastructure.Persistence.Configurations;

/// <summary>
/// RefreshToken varlığının tablo, benzersiz TokenHash indeksi ve AppUser ilişkisini yapılandırır.
/// </summary>
public sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshTokens");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.UserId).IsRequired();
        builder.Property(x => x.TokenFamilyId).IsRequired();

        builder.Property(x => x.TokenHash)
            .IsRequired()
            .HasMaxLength(RefreshToken.TokenHashMaxLength);

        builder.Property(x => x.ExpiresAt).IsRequired();
        builder.Property(x => x.RevokedAt);

        builder.Property(x => x.ReplacedByTokenHash)
            .HasMaxLength(RefreshToken.TokenHashMaxLength);

        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.TokenHash)
            .IsUnique()
            .HasDatabaseName("IX_RefreshTokens_TokenHash");

        builder.HasIndex(x => x.TokenFamilyId)
            .HasDatabaseName("IX_RefreshTokens_TokenFamilyId");

        builder.HasIndex(x => x.UserId)
            .HasDatabaseName("IX_RefreshTokens_UserId");
    }
}
