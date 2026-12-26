using System.Buffers.Text;
using System.Globalization;
using System.Text;
using FluentValidation;
using FluentValidation.Results;

namespace RechLee.Application.Common;

/// <summary>
/// Sayfalama imleçlerini (CreatedAt, Id) Base64Url formatında kodlar ve çözer.
/// </summary>
public static class CursorCodec
{
    public static string Encode(DateTimeOffset createdAt, Guid id)
    {
        var payload = $"{createdAt.ToUniversalTime().UtcTicks.ToString(CultureInfo.InvariantCulture)}:{id:N}";
        var bytes = Encoding.UTF8.GetBytes(payload);
        return Base64Url.EncodeToString(bytes);
    }

    public static (DateTimeOffset CreatedAt, Guid Id)? Decode(string? cursor)
    {
        if (string.IsNullOrWhiteSpace(cursor))
        {
            return null;
        }

        try
        {
            var decodedBytes = Base64Url.DecodeFromChars(cursor.Trim());
            var payload = Encoding.UTF8.GetString(decodedBytes);
            var separatorIndex = payload.IndexOf(':');
            if (separatorIndex <= 0 || separatorIndex >= payload.Length - 1)
            {
                throw CreateInvalidCursorException();
            }

            var ticksSpan = payload.AsSpan(0, separatorIndex);
            var guidSpan = payload.AsSpan(separatorIndex + 1);

            if (!long.TryParse(ticksSpan, NumberStyles.Integer, CultureInfo.InvariantCulture, out var utcTicks) ||
                utcTicks < DateTimeOffset.MinValue.UtcTicks ||
                utcTicks > DateTimeOffset.MaxValue.UtcTicks ||
                !Guid.TryParseExact(guidSpan, "N", out var id) ||
                id == Guid.Empty)
            {
                throw CreateInvalidCursorException();
            }

            var createdAt = new DateTimeOffset(utcTicks, TimeSpan.Zero);
            return (createdAt, id);
        }
        catch (FormatException)
        {
            throw CreateInvalidCursorException();
        }
        catch (ArgumentException)
        {
            throw CreateInvalidCursorException();
        }
    }

    private static ValidationException CreateInvalidCursorException()
    {
        return new ValidationException(
            [new ValidationFailure("Cursor", "Geçersiz sayfalama imleci (cursor) formatı.")]);
    }
}
