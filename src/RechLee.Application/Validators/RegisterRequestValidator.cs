using System.Text.RegularExpressions;
using FluentValidation;
using RechLee.Application.DTOs.Auth;
using RechLee.Domain.Entities;

namespace RechLee.Application.Validators;

/// <summary>
/// Yeni kullanıcı kayıt isteği doğrulayıcısı.
/// </summary>
public sealed partial class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    private static readonly string[] _reservedUserNames = ["me", "search"];

    public RegisterRequestValidator()
    {
        RuleFor(x => x.UserName)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Kullanıcı adı boş olamaz.")
            .Must(u => !string.IsNullOrWhiteSpace(u)).WithMessage("Kullanıcı adı boş olamaz.")
            .Must(u => u is not null && u.Trim().Length >= 3 && u.Trim().Length <= UserProfile.UserNameMaxLength)
            .WithMessage($"Kullanıcı adı 3 ile {UserProfile.UserNameMaxLength} karakter arasında olmalıdır.")
            .Must(u => u is not null && UserNameRegex().IsMatch(u.Trim()))
            .WithMessage("Kullanıcı adı yalnızca harf, rakam, '.', '_' ve '-' karakterlerini içerebilir.")
            .Must(u => u is not null && !_reservedUserNames.Contains(u.Trim(), StringComparer.OrdinalIgnoreCase))
            .WithMessage("Bu kullanıcı adı sistem tarafından ayrılmıştır.");

        RuleFor(x => x.Email)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("E-posta adresi boş olamaz.")
            .MaximumLength(256).WithMessage("E-posta adresi en fazla 256 karakter olabilir.")
            .EmailAddress().WithMessage("Geçerli bir e-posta adresi giriniz.");

        RuleFor(x => x.DisplayName)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Görünen ad boş olamaz.")
            .Must(d => !string.IsNullOrWhiteSpace(d)).WithMessage("Görünen ad boş olamaz.")
            .Must(d => d is not null && d.Trim().Length <= UserProfile.DisplayNameMaxLength)
            .WithMessage($"Görünen ad en fazla {UserProfile.DisplayNameMaxLength} karakter olabilir.");

        RuleFor(x => x.Password)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Parola boş olamaz.")
            .MinimumLength(8).WithMessage("Parola en az 8 karakter olmalıdır.")
            .MaximumLength(128).WithMessage("Parola en fazla 128 karakter olabilir.")
            .Must(p => p is not null && p.Any(char.IsUpper)).WithMessage("Parola en az bir büyük harf içermelidir.")
            .Must(p => p is not null && p.Any(char.IsLower)).WithMessage("Parola en az bir küçük harf içermelidir.")
            .Must(p => p is not null && p.Any(char.IsDigit)).WithMessage("Parola en az bir rakam içermelidir.")
            .Must(p => p is not null && p.Any(ch => !char.IsLetterOrDigit(ch)))
            .WithMessage("Parola en az bir özel karakter içermelidir.");
    }

    [GeneratedRegex("^[a-zA-Z0-9_.-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex UserNameRegex();
}
