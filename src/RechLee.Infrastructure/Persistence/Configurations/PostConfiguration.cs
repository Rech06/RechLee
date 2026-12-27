using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RechLee.Domain.Entities;

namespace RechLee.Infrastructure.Persistence.Configurations;

/// <summary>
/// Post varlığının PostgreSQL tablo, kısmi indeksler, kısıtlar ve soft-delete filtresini yapılandırır.
/// </summary>
public sealed class PostConfiguration : IEntityTypeConfiguration<Post>
{
    public void Configure(EntityTypeBuilder<Post> builder)
    {
        builder.ToTable("Posts", tableBuilder =>
        {
            tableBuilder.HasCheckConstraint(
                "CK_Posts_LikeCount_NonNegative",
                "\"LikeCount\" >= 0");
            tableBuilder.HasCheckConstraint(
                "CK_Posts_CommentCount_NonNegative",
                "\"CommentCount\" >= 0");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.AuthorId).IsRequired();
        builder.Property(x => x.MediaType).IsRequired();

        builder.Property(x => x.MediaUrl)
            .IsRequired()
            .HasMaxLength(Post.MediaUrlMaxLength);

        builder.Property(x => x.ThumbnailUrl)
            .HasMaxLength(Post.ThumbnailUrlMaxLength);

        builder.Property(x => x.AudioUrl)
            .HasMaxLength(Post.AudioUrlMaxLength);

        builder.Property(x => x.Caption)
            .HasMaxLength(Post.CaptionMaxLength);

        builder.Property(x => x.DurationSeconds);

        builder.Property(x => x.LikeCount)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(x => x.CommentCount)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt);

        builder.Property(x => x.IsDeleted)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(x => x.DeletedAt);

        builder.HasOne(x => x.Author)
            .WithMany(x => x.Posts)
            .HasForeignKey(x => x.AuthorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.CreatedAt, x.Id })
            .IsDescending(true, true)
            .HasFilter("\"IsDeleted\" = false")
            .HasDatabaseName("IX_Posts_CreatedAt_Id_Active");

        builder.HasIndex(x => new { x.AuthorId, x.CreatedAt })
            .IsDescending(false, true)
            .HasFilter("\"IsDeleted\" = false")
            .HasDatabaseName("IX_Posts_AuthorId_CreatedAt_Active");

        builder.HasIndex(x => new { x.MediaType, x.CreatedAt })
            .IsDescending(false, true)
            .HasFilter("\"IsDeleted\" = false")
            .HasDatabaseName("IX_Posts_MediaType_CreatedAt_Active");

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}
