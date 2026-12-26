namespace RechLee.API.Models;

/// <summary>
/// Multipart profil fotoğrafı güncelleme form isteği.
/// </summary>
public sealed class UpdateAvatarFormRequest
{
    public IFormFile? File { get; set; }
}
