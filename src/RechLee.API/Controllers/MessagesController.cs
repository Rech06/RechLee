using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RechLee.API.Options;
using RechLee.Application.DTOs.Messages;
using RechLee.Application.DTOs.Posts;
using RechLee.Application.Services.Messages;

namespace RechLee.API.Controllers;

/// <summary>
/// Kullanıcılar arası doğrudan mesajlaşma (DM) sohbet ve mesaj uç noktaları.
/// </summary>
[ApiController]
[Route("api/v1/messages")]
[Authorize]
public sealed class MessagesController : ControllerBase
{
    private readonly IMessageService _messageService;

    public MessagesController(IMessageService messageService)
    {
        _messageService = messageService;
    }

    /// <summary>
    /// Oturum açmış kullanıcının DM sohbetlerini son mesaj tarihine göre imleç sayfalamasıyla listeler.
    /// </summary>
    [HttpGet("conversations")]
    [ProducesResponseType(typeof(CursorPagedResponse<ConversationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CursorPagedResponse<ConversationDto>>> GetConversations(
        [FromQuery] string? cursor = null,
        [FromQuery] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _messageService.GetConversationsAsync(cursor, limit, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Oturum açmış kullanıcının tüm sohbetlerindeki toplam okunmamış mesaj sayısını döner.
    /// </summary>
    [HttpGet("unread-count")]
    [ProducesResponseType(typeof(UnreadMessagesCountDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UnreadMessagesCountDto>> GetUnreadCount(
        CancellationToken cancellationToken = default)
    {
        var result = await _messageService.GetUnreadCountAsync(cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Belirtilen kullanıcı ile olan mesaj geçmişini imleç sayfalamasıyla döner.
    /// </summary>
    [HttpGet("with/{otherUserId:guid}")]
    [ProducesResponseType(typeof(CursorPagedResponse<MessageDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<CursorPagedResponse<MessageDto>>> GetWithUser(
        Guid otherUserId,
        [FromQuery] string? cursor = null,
        [FromQuery] int limit = 30,
        CancellationToken cancellationToken = default)
    {
        var result = await _messageService.GetMessagesWithUserAsync(otherUserId, cursor, limit, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Belirtilen sohbet kimliğine ait mesajları katılımcı doğrulamasıyla imleç sayfalamalı döner.
    /// </summary>
    [HttpGet("conversations/{conversationId:guid}/messages")]
    [ProducesResponseType(typeof(CursorPagedResponse<MessageDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CursorPagedResponse<MessageDto>>> GetConversationMessages(
        Guid conversationId,
        [FromQuery] string? cursor = null,
        [FromQuery] int limit = 30,
        CancellationToken cancellationToken = default)
    {
        var result = await _messageService.GetConversationMessagesAsync(conversationId, cursor, limit, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Başka bir kullanıcıya doğrudan mesaj gönderir.
    /// </summary>
    [HttpPost]
    [EnableRateLimiting(RateLimitingOptions.WritePolicyName)]
    [ProducesResponseType(typeof(MessageDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<MessageDto>> Send(
        [FromBody] SendMessageRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _messageService.SendMessageAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>
    /// Belirtilen sohbette oturum açmış kullanıcıya gelen okunmamış mesajları okundu olarak işaretler.
    /// </summary>
    [HttpPost("conversations/{conversationId:guid}/read")]
    [EnableRateLimiting(RateLimitingOptions.WritePolicyName)]
    [ProducesResponseType(typeof(MarkConversationReadResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<MarkConversationReadResponseDto>> MarkAsRead(
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        var result = await _messageService.MarkConversationAsReadAsync(conversationId, cancellationToken);
        return Ok(result);
    }
}
