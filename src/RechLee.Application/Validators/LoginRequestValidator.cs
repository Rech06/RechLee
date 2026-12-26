using FluentValidation;
using RechLee.Application.DTOs.Auth;

namespace RechLee.Application.Validators;

/// <summary>
/// Kullanıcı giriş isteği doğrulayıcısı.
/// </summary>
public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.EmailOrUserName)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Kullanıcı adı veya e-posta adresi boş olamaz.")
            .Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage("Kullanıcı adı veya e-posta adresi boş olamaz.")
            .MaximumLength(256).WithMessage("Kullanıcı adı veya e-posta en fazla 256 karakter olabilir.");

        RuleFor(x => x.Password)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Parola boş olamaz.")
            .MaximumLength(128).WithMessage("Parola en fazla 128 karakter olabilir.");
    }
}
