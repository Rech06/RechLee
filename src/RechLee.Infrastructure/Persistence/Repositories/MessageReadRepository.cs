using Microsoft.EntityFrameworkCore;
using RechLee.Application.Abstractions.Persistence;
using RechLee.Application.Common;
using RechLee.Application.DTOs.Messages;
using RechLee.Application.DTOs.Posts;
using RechLee.Domain.Entities;

namespace RechLee.Infrastructure.Persistence.Repositories;

/// <summary>
/// Doğrudan mesajlaşma (DM) sohbet ve mesaj sorguları için AsNoTracking projeksiyonlu repository.
/// </summary>
public sealed class MessageReadRepository : IMessageReadRepository
{
    private readonly AppDbContext _dbContext;

    public MessageReadRepository(AppDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<CursorPagedResponse<ConversationDto>> GetConversationsAsync(
        Guid currentUserId,
        DateTimeOffset? cursorTimestamp,
        Guid? cursorId,
        int limit,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Conversation> conversationsQuery = _dbContext.Conversations
            .AsNoTracking()
            .Where(c => c.ParticipantOneId == currentUserId || c.ParticipantTwoId == currentUserId);

        if (cursorTimestamp.HasValue && cursorId.HasValue)
        {
            var cTime = cursorTimestamp.Value;
            var cId = cursorId.Value;
            conversationsQuery = conversationsQuery.Where(c =>
                (c.LastMessageAt ?? c.CreatedAt) < cTime ||
                ((c.LastMessageAt ?? c.CreatedAt) == cTime && c.Id.CompareTo(cId) < 0));
        }

        var rows = await conversationsQuery
            .OrderByDescending(c => c.LastMessageAt ?? c.CreatedAt)
            .ThenByDescending(c => c.Id)
            .Take(limit + 1)
            .Select(c => new
            {
                c.Id,
                SortTimestamp = c.LastMessageAt ?? c.CreatedAt,
                c.LastMessageAt,
                c.LastMessagePreview,
                c.CreatedAt,
                c.ParticipantOneId,
                OneUserName = c.ParticipantOne.UserName,
                OneDisplayName = c.ParticipantOne.DisplayName,
                OneAvatarUrl = c.ParticipantOne.AvatarUrl,
                c.ParticipantTwoId,
                TwoUserName = c.ParticipantTwo.UserName,
                TwoDisplayName = c.ParticipantTwo.DisplayName,
                TwoAvatarUrl = c.ParticipantTwo.AvatarUrl,
                UnreadCount = c.Messages.Count(m => !m.IsDeleted && m.RecipientId == currentUserId && !m.IsRead)
            })
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > limit;
        if (hasMore)
        {
            rows.RemoveAt(rows.Count - 1);
        }

        var items = rows.Select(r =>
        {
            var otherUser = r.ParticipantOneId == currentUserId
                ? new MessageParticipantDto(r.ParticipantTwoId, r.TwoUserName, r.TwoDisplayName, r.TwoAvatarUrl)
                : new MessageParticipantDto(r.ParticipantOneId, r.OneUserName, r.OneDisplayName, r.OneAvatarUrl);

            return new ConversationDto(
                r.Id,
                otherUser,
                r.LastMessageAt,
                r.LastMessagePreview,
                r.UnreadCount,
                r.CreatedAt);
        }).ToArray();

        var nextCursor = hasMore && rows.Count > 0
            ? CursorCodec.Encode(rows[^1].SortTimestamp, rows[^1].Id)
            : null;

        return new CursorPagedResponse<ConversationDto>(items, nextCursor, hasMore);
    }

    public async Task<Guid?> GetConversationIdByParticipantsAsync(
        Guid participantOneId,
        Guid participantTwoId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Conversations
            .AsNoTracking()
            .Where(c => c.ParticipantOneId == participantOneId && c.ParticipantTwoId == participantTwoId)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<Conversation?> GetConversationByParticipantsForUpdateAsync(
        Guid participantOneId,
        Guid participantTwoId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Conversations
            .FirstOrDefaultAsync(
                c => c.ParticipantOneId == participantOneId && c.ParticipantTwoId == participantTwoId,
                cancellationToken);
    }

    public async Task<CursorPagedResponse<MessageDto>> GetConversationMessagesAsync(
        Guid conversationId,
        DateTimeOffset? cursorCreatedAt,
        Guid? cursorId,
        int limit,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Message> messagesQuery = _dbContext.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId);

        if (cursorCreatedAt.HasValue && cursorId.HasValue)
        {
            var cDate = cursorCreatedAt.Value;
            var cId = cursorId.Value;
            messagesQuery = messagesQuery.Where(m =>
                m.CreatedAt < cDate ||
                (m.CreatedAt == cDate && m.Id.CompareTo(cId) < 0));
        }

        var items = await messagesQuery
            .OrderByDescending(m => m.CreatedAt)
            .ThenByDescending(m => m.Id)
            .Take(limit + 1)
            .Select(m => new MessageDto(
                m.Id,
                m.ConversationId,
                m.SenderId,
                m.RecipientId,
                m.Content,
                m.IsRead,
                m.ReadAt,
                m.CreatedAt))
            .ToListAsync(cancellationToken);

        var hasMore = items.Count > limit;
        if (hasMore)
        {
            items.RemoveAt(items.Count - 1);
        }

        var nextCursor = hasMore && items.Count > 0
            ? CursorCodec.Encode(items[^1].CreatedAt, items[^1].Id)
            : null;

        return new CursorPagedResponse<MessageDto>(items, nextCursor, hasMore);
    }

    public async Task<IReadOnlyList<Message>> GetUnreadMessagesForUpdateAsync(
        Guid conversationId,
        Guid recipientId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Messages
            .Where(m => m.ConversationId == conversationId && m.RecipientId == recipientId && !m.IsRead)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> GetUnreadCountAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Messages
            .AsNoTracking()
            .CountAsync(m => m.RecipientId == currentUserId && !m.IsRead, cancellationToken);
    }
}
