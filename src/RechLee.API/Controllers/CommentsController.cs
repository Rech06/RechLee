using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RechLee.API.Options;
using RechLee.Application.DTOs.Comments;
using RechLee.Application.DTOs.Posts;
using RechLee.Application.Services.Comments;

namespace RechLee.API.Controllers;

/// <summary>
/// Gönderi yorumları ve 1 seviye yanıt uç noktaları.
/// </summary>
[ApiController]
[Route("api/v1")]
public sealed class CommentsController : ControllerBase
{
    private readonly ICommentService _commentService;

    public CommentsController(ICommentService commentService)
    {
        _commentService = commentService;
    }

    /// <summary>
    /// Gönderinin kök yorumlarını ve 1. seviye yanıtlarını sayfalı olarak listeler.
    /// </summary>
    [HttpGet("posts/{postId:guid}/comments")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(CursorPagedResponse<CommentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CursorPagedResponse<CommentDto>>> GetByPostId(
        Guid postId,
        [FromQuery] string? cursor = null,
        [FromQuery] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _commentService.GetByPostIdAsync(postId, cursor, limit, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Gönderiye yeni yorum veya mevcut bir kök yoruma 1. seviye yanıt ekler.
    /// </summary>
    [HttpPost("posts/{postId:guid}/comments")]
    [Authorize]
    [EnableRateLimiting(RateLimitingOptions.WritePolicyName)]
    [ProducesResponseType(typeof(CommentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<CommentDto>> Create(
        Guid postId,
        [FromBody] CreateCommentRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _commentService.CreateAsync(postId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>
    /// Yorumu, yorum sahibi veya ilgili gönderinin sahibi yetkisiyle soft delete yapar.
    /// </summary>
    [HttpDelete("comments/{commentId:guid}")]
    [Authorize]
    [EnableRateLimiting(RateLimitingOptions.WritePolicyName)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Delete(
        Guid commentId,
        CancellationToken cancellationToken)
    {
        await _commentService.DeleteAsync(commentId, cancellationToken);
        return NoContent();
    }
}
