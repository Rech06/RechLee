using FluentValidation;
using RechLee.Application.Abstractions.Identity;
using RechLee.Application.Abstractions.Persistence;
using RechLee.Application.Abstractions.Realtime;
using RechLee.Application.Common;
using RechLee.Application.Common.Exceptions;
using RechLee.Application.DTOs.Messages;
using RechLee.Application.DTOs.Posts;
using RechLee.Domain.Entities;

namespace RechLee.Application.Services.Messages;

/// <summary>
/// Doğrudan mesajlaşma (DM) sohbet listeleme, mesaj gönderme, IDOR korumalı okuma ve okundu işaretleme işlemlerini yürütür.
/// </summary>
public sealed class MessageService : IMessageService
{
    private const int DefaultConversationsLimit = 20;
    private const int DefaultMessagesLimit = 30;
    private const int MaxLimit = 30;

    private readonly ICurrentUserService _currentUserService;
    private readonly IGenericRepository<UserProfile> _userProfileRepository;
    private readonly IGenericRepository<Conversation> _conversationRepository;
    private readonly IGenericRepository<Message> _messageRepository;
    private readonly IMessageReadRepository _messageReadRepository;
    private readonly IDatabaseTransactionManager _transactionManager;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<SendMessageRequest> _sendValidator;
    private readonly IRealtimeNotifier _realtimeNotifier;

    public MessageService(
        ICurrentUserService currentUserService,
        IGenericRepository<UserProfile> userProfileRepository,
        IGenericRepository<Conversation> conversationRepository,
        IGenericRepository<Message> messageRepository,
        IMessageReadRepository messageReadRepository,
        IDatabaseTransactionManager transactionManager,
        IUnitOfWork unitOfWork,
        IValidator<SendMessageRequest> sendValidator,
        IRealtimeNotifier realtimeNotifier)
    {
        _currentUserService = currentUserService;
        _userProfileRepository = userProfileRepository;
        _conversationRepository = conversationRepository;
        _messageRepository = messageRepository;
        _messageReadRepository = messageReadRepository;
        _transactionManager = transactionManager;
        _unitOfWork = unitOfWork;
        _sendValidator = sendValidator;
        _realtimeNotifier = realtimeNotifier;
    }

    public async Task<CursorPagedResponse<ConversationDto>> GetConversationsAsync(
        string? cursor = null,
        int limit = DefaultConversationsLimit,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = RequireCurrentUserId();
        var decodedCursor = CursorCodec.Decode(cursor);
        var clampedLimit = Math.Clamp(limit, 1, MaxLimit);

        return await _messageReadRepository.GetConversationsAsync(
            currentUserId,
            decodedCursor?.CreatedAt,
            decodedCursor?.Id,
            clampedLimit,
            cancellationToken);
    }

    public async Task<UnreadMessagesCountDto> GetUnreadCountAsync(
        CancellationToken cancellationToken = default)
    {
        var currentUserId = RequireCurrentUserId();
        var count = await _messageReadRepository.GetUnreadCountAsync(currentUserId, cancellationToken);
        return new UnreadMessagesCountDto(count);
    }

    public async Task<CursorPagedResponse<MessageDto>> GetMessagesWithUserAsync(
        Guid otherUserId,
        string? cursor = null,
        int limit = DefaultMessagesLimit,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = RequireCurrentUserId();

        if (otherUserId == currentUserId)
        {
            throw new BusinessRuleException(
                "Kendinizle olan sohbet geçmişini görüntüleyemezsiniz.",
                "SELF_MESSAGE_NOT_ALLOWED");
        }

        var otherUserExists = await _userProfileRepository.ExistsAsync(
            u => u.Id == otherUserId,
            cancellationToken);

        if (!otherUserExists)
        {
            throw new NotFoundException("Kullanıcı bulunamadı.", "USER_NOT_FOUND");
        }

        var decodedCursor = CursorCodec.Decode(cursor);
        var clampedLimit = Math.Clamp(limit, 1, MaxLimit);

        var (participantOneId, participantTwoId) = Conversation.NormalizeParticipants(currentUserId, otherUserId);
        var conversationId = await _messageReadRepository.GetConversationIdByParticipantsAsync(
            participantOneId,
            participantTwoId,
            cancellationToken);

        if (!conversationId.HasValue)
        {
            return new CursorPagedResponse<MessageDto>([], null, false);
        }

        return await _messageReadRepository.GetConversationMessagesAsync(
            conversationId.Value,
            decodedCursor?.CreatedAt,
            decodedCursor?.Id,
            clampedLimit,
            cancellationToken);
    }

    public async Task<CursorPagedResponse<MessageDto>> GetConversationMessagesAsync(
        Guid conversationId,
        string? cursor = null,
        int limit = DefaultMessagesLimit,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = RequireCurrentUserId();
        var decodedCursor = CursorCodec.Decode(cursor);
        var clampedLimit = Math.Clamp(limit, 1, MaxLimit);

        var conversation = await _conversationRepository.GetByIdAsync(conversationId, cancellationToken)
            ?? throw new NotFoundException("Sohbet bulunamadı.", "CONVERSATION_NOT_FOUND");

        if (!conversation.IsParticipant(currentUserId))
        {
            throw new ForbiddenException("Bu sohbete erişim yetkiniz yok.", "FORBIDDEN_ACTION");
        }

        return await _messageReadRepository.GetConversationMessagesAsync(
            conversationId,
            decodedCursor?.CreatedAt,
            decodedCursor?.Id,
            clampedLimit,
            cancellationToken);
    }

    public async Task<MessageDto> SendMessageAsync(
        SendMessageRequest request,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = RequireCurrentUserId();

        await ValidationGuard.ValidateAndThrowAsync(_sendValidator, request, cancellationToken);

        if (request.RecipientId == currentUserId)
        {
            throw new BusinessRuleException(
                "Kendinize mesaj gönderemezsiniz.",
                "SELF_MESSAGE_NOT_ALLOWED");
        }

        var recipientExists = await _userProfileRepository.ExistsAsync(
            u => u.Id == request.RecipientId,
            cancellationToken);

        if (!recipientExists)
        {
            throw new NotFoundException("Alıcı kullanıcı bulunamadı.", "USER_NOT_FOUND");
        }

        var createdMessage = await _transactionManager.ExecuteInTransactionAsync(async ct =>
        {
            var (participantOneId, participantTwoId) = Conversation.NormalizeParticipants(
                currentUserId,
                request.RecipientId);

            var conversation = await _messageReadRepository.GetConversationByParticipantsForUpdateAsync(
                participantOneId,
                participantTwoId,
                ct);

            if (conversation is null)
            {
                conversation = new Conversation(currentUserId, request.RecipientId);
                await _conversationRepository.AddAsync(conversation, ct);
            }

            var utcNow = DateTimeOffset.UtcNow;
            var message = new Message(
                conversation.Id,
                currentUserId,
                request.RecipientId,
                request.Content,
                createdAt: utcNow);

            await _messageRepository.AddAsync(message, ct);
            conversation.UpdateLastMessage(message.Content, utcNow);

            await _unitOfWork.SaveChangesAsync(ct);

            return new MessageDto(
                message.Id,
                message.ConversationId,
                message.SenderId,
                message.RecipientId,
                message.Content,
                message.IsRead,
                message.ReadAt,
                message.CreatedAt);
        }, cancellationToken);

        await _realtimeNotifier.NotifyMessageReceivedAsync(createdMessage, cancellationToken);

        return createdMessage;
    }

    public async Task<MarkConversationReadResponseDto> MarkConversationAsReadAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = RequireCurrentUserId();

        var conversation = await _conversationRepository.GetByIdAsync(conversationId, cancellationToken)
            ?? throw new NotFoundException("Sohbet bulunamadı.", "CONVERSATION_NOT_FOUND");

        if (!conversation.IsParticipant(currentUserId))
        {
            throw new ForbiddenException("Bu sohbeti okundu olarak işaretleme yetkiniz yok.", "FORBIDDEN_ACTION");
        }

        var readAt = DateTimeOffset.UtcNow;
        var unreadMessages = await _messageReadRepository.GetUnreadMessagesForUpdateAsync(
            conversationId,
            currentUserId,
            cancellationToken);

        if (unreadMessages.Count > 0)
        {
            foreach (var message in unreadMessages)
            {
                message.MarkAsRead(readAt);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            var otherParticipantId = conversation.GetOtherParticipantId(currentUserId);
            await _realtimeNotifier.NotifyMessagesReadAsync(
                conversationId,
                currentUserId,
                otherParticipantId,
                readAt,
                cancellationToken);
        }

        return new MarkConversationReadResponseDto(conversationId, unreadMessages.Count, readAt);
    }

    private Guid RequireCurrentUserId()
    {
        return _currentUserService.UserId
            ?? throw new UnauthorizedAccessException("Oturum açmanız gerekiyor.");
    }
}
