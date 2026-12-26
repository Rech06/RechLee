using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RechLee.API.Models;
using RechLee.API.Options;
using RechLee.Application.DTOs.Posts;
using RechLee.Application.DTOs.Users;
using RechLee.Application.Services.Users;
using RechLee.Domain.Enums;

namespace RechLee.API.Controllers;

/// <summary>
/// Kullanıcı arama, profil yönetimi, avatar yükleme ve takip uç noktaları.
/// </summary>
[ApiController]
[Route("api/v1/users")]
public sealed class UsersController : ControllerBase
{
    private const long MaxAvatarMultipartBytes = 6L * 1024 * 1024;

    private readonly IUserService _userService;

    public UsersController(IUserService userService)
    {
        _userService = userService;
    }

    /// <summary>
    /// Kullanıcı adı veya görünen ada göre kullanıcıları arar.
    /// </summary>
    [HttpGet("search")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(CursorPagedResponse<UserSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CursorPagedResponse<UserSummaryDto>>> Search(
        [FromQuery] string? q = null,
        [FromQuery] string? cursor = null,
        [FromQuery] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _userService.SearchAsync(q, cursor, limit, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Kullanıcı adına göre herkese açık profil özetini getirir.
    /// </summary>
    [HttpGet("{username}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserProfileDto>> GetByUsername(
        string username,
        CancellationToken cancellationToken)
    {
        var profile = await _userService.GetByUsernameAsync(username, cancellationToken);
        return Ok(profile);
    }

    /// <summary>
    /// Kullanıcının gönderi ve Reels ızgarasını sayfalı olarak getirir.
    /// </summary>
    [HttpGet("{username}/posts")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(CursorPagedResponse<PostDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CursorPagedResponse<PostDto>>> GetUserPosts(
        string username,
        [FromQuery] MediaType? mediaType = null,
        [FromQuery] string? cursor = null,
        [FromQuery] int limit = 15,
        CancellationToken cancellationToken = default)
    {
        var result = await _userService.GetUserPostsAsync(username, mediaType, cursor, limit, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Kullanıcının takipçilerini sayfalı olarak listeler.
    /// </summary>
    [HttpGet("{username}/followers")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(CursorPagedResponse<UserSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CursorPagedResponse<UserSummaryDto>>> GetFollowers(
        string username,
        [FromQuery] string? cursor = null,
        [FromQuery] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _userService.GetFollowersAsync(username, cursor, limit, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Kullanıcının takip ettiği hesapları sayfalı olarak listeler.
    /// </summary>
    [HttpGet("{username}/following")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(CursorPagedResponse<UserSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CursorPagedResponse<UserSummaryDto>>> GetFollowing(
        string username,
        [FromQuery] string? cursor = null,
        [FromQuery] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _userService.GetFollowingAsync(username, cursor, limit, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Oturum açmış kullanıcının kullanıcı adı, görünen ad ve biyografi bilgilerini günceller.
    /// </summary>
    [HttpPut("me")]
    [Authorize]
    [EnableRateLimiting(RateLimitingOptions.WritePolicyName)]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<UserProfileDto>> UpdateProfile(
        [FromBody] UpdateProfileRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _userService.UpdateProfileAsync(request, cancellationToken);
        return Ok(updated);
    }

    /// <summary>
    /// Oturum açmış kullanıcının profil fotoğrafını günceller.
    /// </summary>
    [HttpPut("me/avatar")]
    [Authorize]
    [EnableRateLimiting(RateLimitingOptions.WritePolicyName)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxAvatarMultipartBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxAvatarMultipartBytes)]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<UserProfileDto>> UpdateAvatar(
        [FromForm] UpdateAvatarFormRequest form,
        CancellationToken cancellationToken)
    {
        var (fileInput, fileStream) = FormFileMapper.ToMediaUploadInput(form.File);
        using (fileStream)
        {
            var updated = await _userService.UpdateAvatarAsync(new UpdateAvatarRequest(fileInput), cancellationToken);
            return Ok(updated);
        }
    }

    /// <summary>
    /// Hedef kullanıcıyı idempotent olarak takip eder.
    /// </summary>
    [HttpPost("{userId:guid}/follow")]
    [Authorize]
    [EnableRateLimiting(RateLimitingOptions.WritePolicyName)]
    [ProducesResponseType(typeof(FollowStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<FollowStatusDto>> Follow(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var result = await _userService.FollowAsync(userId, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Hedef kullanıcıyı idempotent olarak takipten çıkar.
    /// </summary>
    [HttpDelete("{userId:guid}/follow")]
    [Authorize]
    [EnableRateLimiting(RateLimitingOptions.WritePolicyName)]
    [ProducesResponseType(typeof(FollowStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<FollowStatusDto>> Unfollow(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var result = await _userService.UnfollowAsync(userId, cancellationToken);
        return Ok(result);
    }
}
