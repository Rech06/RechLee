using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RechLee.Domain.Entities;

namespace RechLee.Infrastructure.Persistence.Configurations;

/// <summary>
/// Message varlığının PostgreSQL tablo, kısmi indeksler, kısıtlar ve soft-delete filtresini yapılandırır.
/// </summary>
public sealed class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        builder.ToTable("Messages", tableBuilder =>
        {
            tableBuilder.HasCheckConstraint(
                "CK_Messages_DistinctParticipants",
                "\"SenderId\" <> \"RecipientId\"");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.ConversationId).IsRequired();
        builder.Property(x => x.SenderId).IsRequired();
        builder.Property(x => x.RecipientId).IsRequired();

        builder.Property(x => x.Content)
            .IsRequired()
            .HasMaxLength(Message.ContentMaxLength);

        builder.Property(x => x.IsRead)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(x => x.ReadAt);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt);

        builder.Property(x => x.IsDeleted)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(x => x.DeletedAt);

        builder.HasOne(x => x.Conversation)
            .WithMany(x => x.Messages)
            .HasForeignKey(x => x.ConversationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Sender)
            .WithMany()
            .HasForeignKey(x => x.SenderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Recipient)
            .WithMany()
            .HasForeignKey(x => x.RecipientId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.ConversationId, x.CreatedAt, x.Id })
            .IsDescending(false, true, true)
            .HasFilter("\"IsDeleted\" = false")
            .HasDatabaseName("IX_Messages_ConversationId_CreatedAt_Id");

        builder.HasIndex(x => new { x.RecipientId, x.IsRead })
            .HasFilter("\"IsDeleted\" = false")
            .HasDatabaseName("IX_Messages_RecipientId_IsRead");

        builder.HasQueryFilter(x => !x.IsDeleted && !x.Sender.IsDeleted && !x.Recipient.IsDeleted);
    }
}
