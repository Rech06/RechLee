using RechLee.Application.DTOs.Media;

namespace RechLee.Application.DTOs.Users;

/// <summary>
/// Kullanıcı profil fotoğrafı güncelleme isteği.
/// </summary>
public sealed record UpdateAvatarRequest(MediaUploadInput File);
