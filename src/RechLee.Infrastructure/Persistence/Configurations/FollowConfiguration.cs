using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RechLee.Domain.Entities;

namespace RechLee.Infrastructure.Persistence.Configurations;

/// <summary>
/// Follow varlığının benzersiz bileşik indeks, self-follow kısıtı ve ilişki filtrelerini yapılandırır.
/// </summary>
public sealed class FollowConfiguration : IEntityTypeConfiguration<Follow>
{
    public void Configure(EntityTypeBuilder<Follow> builder)
    {
        builder.ToTable("Follows", tableBuilder =>
        {
            tableBuilder.HasCheckConstraint(
                "CK_Follows_NoSelfFollow",
                "\"FollowerId\" <> \"FollowingId\"");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.FollowerId).IsRequired();
        builder.Property(x => x.FollowingId).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt);

        builder.HasOne(x => x.Follower)
            .WithMany(x => x.Following)
            .HasForeignKey(x => x.FollowerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Following)
            .WithMany(x => x.Followers)
            .HasForeignKey(x => x.FollowingId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.FollowerId, x.FollowingId })
            .IsUnique()
            .HasDatabaseName("IX_Follows_FollowerId_FollowingId");

        // Takipçi veya takip edilen profil soft-delete edildiğinde 10622 uyarısı olmadan tutarlı filtre sağlar.
        builder.HasQueryFilter(x => !x.Follower.IsDeleted && !x.Following.IsDeleted);
    }
}
