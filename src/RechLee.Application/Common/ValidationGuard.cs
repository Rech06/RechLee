using FluentValidation;

namespace RechLee.Application.Common;

internal static class ValidationGuard
{
    public static async Task ValidateAndThrowAsync<T>(
        IValidator<T> validator,
        T instance,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(instance);
        await validator.ValidateAndThrowAsync(instance, cancellationToken);
    }
}
