using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RechLee.API.Models;
using RechLee.API.Options;
using RechLee.Application.DTOs.Likes;
using RechLee.Application.DTOs.Posts;
using RechLee.Application.Services.Likes;
using RechLee.Application.Services.Posts;
using RechLee.Domain.Enums;

namespace RechLee.API.Controllers;

/// <summary>
/// Gönderi, Reels akışı ve beğeni uç noktaları.
/// </summary>
[ApiController]
[Route("api/v1/posts")]
public sealed class PostsController : ControllerBase
{
    private const long MaxPostMultipartBytes = 70L * 1024 * 1024;

    private readonly IPostService _postService;
    private readonly ILikeService _likeService;

    public PostsController(
        IPostService postService,
        ILikeService likeService)
    {
        _postService = postService;
        _likeService = likeService;
    }

    /// <summary>
    /// Keşfet veya takip edilen kullanıcıların gönderi akışını imleç (cursor) sayfalamasıyla döner.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(CursorPagedResponse<PostDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CursorPagedResponse<PostDto>>> GetFeed(
        [FromQuery] FeedType feed = FeedType.Explore,
        [FromQuery] string? q = null,
        [FromQuery] MediaType? mediaType = null,
        [FromQuery] string? cursor = null,
        [FromQuery] int limit = 15,
        CancellationToken cancellationToken = default)
    {
        var result = await _postService.GetFeedAsync(feed, q, mediaType, cursor, limit, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Dikey Reels video akışını imleç (cursor) sayfalamasıyla döner.
    /// </summary>
    [HttpGet("reels")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(CursorPagedResponse<PostDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CursorPagedResponse<PostDto>>> GetReels(
        [FromQuery] string? cursor = null,
        [FromQuery] int limit = 15,
        CancellationToken cancellationToken = default)
    {
        var result = await _postService.GetReelsAsync(cursor, limit, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Tekil gönderi detayını getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PostDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PostDto>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var post = await _postService.GetByIdAsync(id, cancellationToken);
        return Ok(post);
    }

    /// <summary>
    /// Yeni fotoğraf veya Reels videosu gönderisi paylaşır.
    /// </summary>
    [HttpPost]
    [Authorize]
    [EnableRateLimiting(RateLimitingOptions.WritePolicyName)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxPostMultipartBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxPostMultipartBytes)]
    [ProducesResponseType(typeof(PostDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<PostDto>> Create(
        [FromForm] CreatePostFormRequest form,
        CancellationToken cancellationToken)
    {
        var (fileInput, fileStream) = FormFileMapper.ToMediaUploadInput(form.File);
        var (thumbInput, thumbStream) = FormFileMapper.ToMediaUploadInput(form.Thumbnail);
        var (audioInput, audioStream) = FormFileMapper.ToMediaUploadInput(form.AudioFile);

        using (fileStream)
        using (thumbStream)
        using (audioStream)
        {
            var request = new CreatePostRequest(
                fileInput,
                form.Thumbnail is null ? null : thumbInput,
                form.Caption,
                form.DurationSeconds,
                form.AudioFile is null ? null : audioInput,
                form.AudioUrl);

            var created = await _postService.CreatePostAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }
    }

    /// <summary>
    /// Yalnızca gönderi sahibi tarafından gönderiyi soft delete olarak siler.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [Authorize]
    [EnableRateLimiting(RateLimitingOptions.WritePolicyName)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Delete(
        Guid id,
        CancellationToken cancellationToken)
    {
        await _postService.DeletePostAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Gönderiyi idempotent olarak beğenir.
    /// </summary>
    [HttpPost("{id:guid}/likes")]
    [Authorize]
    [EnableRateLimiting(RateLimitingOptions.WritePolicyName)]
    [ProducesResponseType(typeof(LikeStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<LikeStatusDto>> Like(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await _likeService.LikePostAsync(id, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Gönderi beğenisini idempotent olarak geri alır.
    /// </summary>
    [HttpDelete("{id:guid}/likes")]
    [Authorize]
    [EnableRateLimiting(RateLimitingOptions.WritePolicyName)]
    [ProducesResponseType(typeof(LikeStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<LikeStatusDto>> Unlike(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await _likeService.UnlikePostAsync(id, cancellationToken);
        return Ok(result);
    }
}
