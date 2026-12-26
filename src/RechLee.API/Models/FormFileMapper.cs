using RechLee.Application.DTOs.Media;

namespace RechLee.API.Models;

internal static class FormFileMapper
{
    public static (MediaUploadInput Input, IDisposable? StreamOwner) ToMediaUploadInput(IFormFile? formFile)
    {
        if (formFile is null)
        {
            return (new MediaUploadInput(Stream.Null, string.Empty, string.Empty, 0), null);
        }

        var stream = formFile.OpenReadStream();
        var input = new MediaUploadInput(
            stream,
            formFile.FileName,
            formFile.ContentType ?? string.Empty,
            formFile.Length);

        return (input, stream);
    }
}
