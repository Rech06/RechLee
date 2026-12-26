using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RechLee.Domain.Entities;

namespace RechLee.Infrastructure.Persistence.Configurations;

/// <summary>
/// UserProfile varlığının PostgreSQL tablo, sütun, indeks, kısıt ve soft-delete filtresini yapılandırır.
/// </summary>
public sealed class UserProfileConfiguration : IEntityTypeConfiguration<UserProfile>
{
    public void Configure(EntityTypeBuilder<UserProfile> builder)
    {
        builder.ToTable("UserProfiles", tableBuilder =>
        {
            tableBuilder.HasCheckConstraint(
                "CK_UserProfiles_FollowerCount_NonNegative",
                "\"FollowerCount\" >= 0");
            tableBuilder.HasCheckConstraint(
                "CK_UserProfiles_FollowingCount_NonNegative",
                "\"FollowingCount\" >= 0");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.UserName)
            .IsRequired()
            .HasMaxLength(UserProfile.UserNameMaxLength);

        builder.Property(x => x.DisplayName)
            .IsRequired()
            .HasMaxLength(UserProfile.DisplayNameMaxLength);

        builder.Property(x => x.Bio)
            .HasMaxLength(UserProfile.BioMaxLength);

        builder.Property(x => x.AvatarUrl)
            .HasMaxLength(UserProfile.AvatarUrlMaxLength);

        builder.Property(x => x.FollowerCount)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(x => x.FollowingCount)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt);

        builder.Property(x => x.IsDeleted)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(x => x.DeletedAt);

        builder.HasIndex(x => x.UserName)
            .IsUnique()
            .HasDatabaseName("IX_UserProfiles_UserName");

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}
