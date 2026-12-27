using FluentValidation;
using RechLee.Application.DTOs.Messages;
using RechLee.Domain.Entities;

namespace RechLee.Application.Validators;

/// <summary>
/// Doğrudan mesaj gönderme isteği doğrulayıcısı.
/// </summary>
public sealed class SendMessageRequestValidator : AbstractValidator<SendMessageRequest>
{
    public SendMessageRequestValidator()
    {
        RuleFor(x => x.RecipientId)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Alıcı kullanıcı kimliği boş olamaz.");

        RuleFor(x => x.Content)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Mesaj içeriği boş olamaz.")
            .Must(c => !string.IsNullOrWhiteSpace(c)).WithMessage("Mesaj içeriği boş olamaz.")
            .Must(c => c is not null && c.Trim().Length <= Message.ContentMaxLength)
            .WithMessage($"Mesaj içeriği en fazla {Message.ContentMaxLength} karakter olabilir.");
    }
}
