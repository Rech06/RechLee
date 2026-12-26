using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RechLee.Application.DTOs.Admin;
using RechLee.Application.Services.Admin;

namespace RechLee.API.Controllers;

/// <summary>
/// Yalnızca Admin rolüne açık platform özeti ve moderasyon uç noktaları.
/// </summary>
[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "Admin")]
public sealed class AdminController : ControllerBase
{
    private readonly IAdminService _adminService;

    public AdminController(IAdminService adminService)
    {
        _adminService = adminService;
    }

    /// <summary>
    /// Sistem geneli kullanıcı, gönderi, yorum, beğeni ve takip özetini döner.
    /// </summary>
    [HttpGet("overview")]
    [ProducesResponseType(typeof(AdminOverviewDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<AdminOverviewDto>> GetOverview(CancellationToken cancellationToken)
    {
        var overview = await _adminService.GetOverviewAsync(cancellationToken);
        return Ok(overview);
    }

    /// <summary>
    /// Herhangi bir gönderiyi yönetici moderasyon yetkisiyle soft delete yapar.
    /// </summary>
    [HttpDelete("posts/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeletePost(
        Guid id,
        CancellationToken cancellationToken)
    {
        await _adminService.DeletePostAsync(id, cancellationToken);
        return NoContent();
    }
}
