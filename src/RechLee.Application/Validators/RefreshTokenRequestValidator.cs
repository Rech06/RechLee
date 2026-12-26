using FluentValidation;
using RechLee.Application.DTOs.Auth;

namespace RechLee.Application.Validators;

/// <summary>
/// Refresh Token yenileme isteği doğrulayıcısı.
/// </summary>
public sealed class RefreshTokenRequestValidator : AbstractValidator<RefreshTokenRequest>
{
    public RefreshTokenRequestValidator()
    {
        RuleFor(x => x.RefreshToken)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Yenileme anahtarı (RefreshToken) boş olamaz.")
            .Must(t => !string.IsNullOrWhiteSpace(t)).WithMessage("Yenileme anahtarı (RefreshToken) boş olamaz.")
            .MaximumLength(512).WithMessage("Yenileme anahtarı geçersiz uzunlukta.");
    }
}
