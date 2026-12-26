using FluentValidation;
using RechLee.Application.DTOs.Comments;
using RechLee.Domain.Entities;

namespace RechLee.Application.Validators;

/// <summary>
/// Yorum veya 1. seviye yanıt oluşturma isteği doğrulayıcısı.
/// </summary>
public sealed class CreateCommentRequestValidator : AbstractValidator<CreateCommentRequest>
{
    public CreateCommentRequestValidator()
    {
        RuleFor(x => x.Content)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Yorum içeriği boş olamaz.")
            .Must(c => !string.IsNullOrWhiteSpace(c)).WithMessage("Yorum içeriği boş olamaz.")
            .Must(c => c is not null && c.Trim().Length <= Comment.ContentMaxLength)
            .WithMessage($"Yorum içeriği en fazla {Comment.ContentMaxLength} karakter olabilir.");

        RuleFor(x => x.ParentCommentId)
            .Cascade(CascadeMode.Stop)
            .Must(id => !id.HasValue || id.Value != Guid.Empty)
            .WithMessage("Üst yorum kimliği geçersiz.");
    }
}
