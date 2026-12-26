using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RechLee.Domain.Entities;

namespace RechLee.Infrastructure.Persistence.Configurations;

/// <summary>
/// Comment varlığının 1 seviye yanıt hiyerarşisi, indeks ve soft-delete filtresini yapılandırır.
/// </summary>
public sealed class CommentConfiguration : IEntityTypeConfiguration<Comment>
{
    public void Configure(EntityTypeBuilder<Comment> builder)
    {
        builder.ToTable("Comments");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.PostId).IsRequired();
        builder.Property(x => x.AuthorId).IsRequired();
        builder.Property(x => x.ParentCommentId);

        builder.Property(x => x.Content)
            .IsRequired()
            .HasMaxLength(Comment.ContentMaxLength);

        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt);

        builder.Property(x => x.IsDeleted)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(x => x.DeletedAt);

        builder.HasOne(x => x.Post)
            .WithMany(x => x.Comments)
            .HasForeignKey(x => x.PostId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Author)
            .WithMany(x => x.Comments)
            .HasForeignKey(x => x.AuthorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ParentComment)
            .WithMany(x => x.Replies)
            .HasForeignKey(x => x.ParentCommentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.PostId, x.CreatedAt })
            .HasFilter("\"IsDeleted\" = false")
            .HasDatabaseName("IX_Comments_PostId_CreatedAt_Active");

        builder.HasIndex(x => x.ParentCommentId)
            .HasDatabaseName("IX_Comments_ParentCommentId");

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}
