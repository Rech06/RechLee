using FluentValidation;
using RechLee.Application.Common;
using RechLee.Application.DTOs.Users;

namespace RechLee.Application.Validators;

/// <summary>
/// Kullanıcı profil fotoğrafı güncelleme isteği doğrulayıcısı.
/// </summary>
public sealed class UpdateAvatarRequestValidator : AbstractValidator<UpdateAvatarRequest>
{
    public UpdateAvatarRequestValidator()
    {
        RuleFor(x => x.File)
            .Cascade(CascadeMode.Stop)
            .Custom((file, context) => MediaUploadRuleHelper.ValidateImageUpload(
                file,
                context,
                nameof(UpdateAvatarRequest.File),
                MediaConstants.MaxAvatarSizeBytes,
                "5 MB"));
    }
}
