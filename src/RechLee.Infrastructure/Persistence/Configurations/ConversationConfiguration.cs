using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RechLee.Domain.Entities;

namespace RechLee.Infrastructure.Persistence.Configurations;

/// <summary>
/// Conversation varlığının kanonik katılımcı benzersizlik indeksi, kısıtları ve kullanıcı filtresini yapılandırır.
/// </summary>
public sealed class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.ToTable("Conversations", tableBuilder =>
        {
            tableBuilder.HasCheckConstraint(
                "CK_Conversations_DistinctParticipants",
                "\"ParticipantOneId\" <> \"ParticipantTwoId\"");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.ParticipantOneId).IsRequired();
        builder.Property(x => x.ParticipantTwoId).IsRequired();
        builder.Property(x => x.LastMessageAt);

        builder.Property(x => x.LastMessagePreview)
            .HasMaxLength(Conversation.LastMessagePreviewMaxLength);

        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt);

        builder.HasOne(x => x.ParticipantOne)
            .WithMany()
            .HasForeignKey(x => x.ParticipantOneId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ParticipantTwo)
            .WithMany()
            .HasForeignKey(x => x.ParticipantTwoId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.ParticipantOneId, x.ParticipantTwoId })
            .IsUnique()
            .HasDatabaseName("IX_Conversations_ParticipantOneId_ParticipantTwoId");

        builder.HasIndex(x => x.LastMessageAt)
            .IsDescending(true)
            .HasDatabaseName("IX_Conversations_LastMessageAt");

        builder.HasQueryFilter(x => !x.ParticipantOne.IsDeleted && !x.ParticipantTwo.IsDeleted);
    }
}
