using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RechLee.Application.Abstractions.Media;
using RechLee.Application.Common.Exceptions;

namespace RechLee.API.Controllers;

/// <summary>
/// HTTP 206 Range destekli güvenli medya ve thumbnail sunum uç noktası.
/// </summary>
[ApiController]
[Route("api/v1/media")]
public sealed class MediaController : ControllerBase
{
    private readonly IMediaStorageService _mediaStorageService;

    public MediaController(IMediaStorageService mediaStorageService)
    {
        _mediaStorageService = mediaStorageService;
    }

    /// <summary>
    /// Doğrulanmış medya veya thumbnail dosyasını Range desteği ve nosniff başlığı ile sunar.
    /// </summary>
    [HttpGet("{bucket}/{fileName}")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status206PartialContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public IActionResult GetMedia(string bucket, string fileName)
    {
        var descriptor = _mediaStorageService.GetMediaFile(bucket, fileName)
            ?? throw new NotFoundException("Medya dosyası bulunamadı.", "MEDIA_NOT_FOUND");

        Response.Headers.XContentTypeOptions = "nosniff";
        return PhysicalFile(descriptor.PhysicalPath, descriptor.ContentType, enableRangeProcessing: true);
    }
}
