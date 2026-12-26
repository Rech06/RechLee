using System.Text.RegularExpressions;
using FluentValidation;
using RechLee.Application.DTOs.Users;
using RechLee.Domain.Entities;

namespace RechLee.Application.Validators;

/// <summary>
/// Kullanıcı profil güncelleme isteği doğrulayıcısı.
/// </summary>
public sealed partial class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    private static readonly string[] _reservedUserNames = ["me", "search"];

    public UpdateProfileRequestValidator()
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

        RuleFor(x => x.DisplayName)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Görünen ad boş olamaz.")
            .Must(d => !string.IsNullOrWhiteSpace(d)).WithMessage("Görünen ad boş olamaz.")
            .Must(d => d is not null && d.Trim().Length <= UserProfile.DisplayNameMaxLength)
            .WithMessage($"Görünen ad en fazla {UserProfile.DisplayNameMaxLength} karakter olabilir.");

        RuleFor(x => x.Bio)
            .Cascade(CascadeMode.Stop)
            .Must(b => b is null || b.Trim().Length <= UserProfile.BioMaxLength)
            .WithMessage($"Biyografi en fazla {UserProfile.BioMaxLength} karakter olabilir.");
    }

    [GeneratedRegex("^[a-zA-Z0-9_.-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex UserNameRegex();
}
