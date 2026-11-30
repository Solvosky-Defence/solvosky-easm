using System.Buffers.Text;
using System.Text.Json;

using FluentValidation;
using FluentValidation.Results;

namespace SolvoSky.Easm.Application.Common.Paging;

/// <summary>
/// Encodes keyset-paging positions as opaque, URL-safe cursors (Base64Url JSON).
/// Clients never build cursors; a tampered cursor can only move within data the tenant filter already allows.
/// </summary>
public static class CursorCodec
{
    public const int MaxCursorLength = 512;

    public static string Encode<T>(T position)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(position);
        var cursor = Base64Url.EncodeToString(bytes);

        return cursor.Length <= MaxCursorLength
            ? cursor
            : throw new InvalidOperationException("Cursor position is too large.");
    }

    /// <exception cref="ValidationException">When the cursor is missing, too long or malformed.</exception>
    public static T Decode<T>(string? cursor)
    {
        if (string.IsNullOrWhiteSpace(cursor) || cursor.Length > MaxCursorLength)
        {
            throw Invalid();
        }

        try
        {
            var bytes = Base64Url.DecodeFromChars(cursor);
            return JsonSerializer.Deserialize<T>(bytes) ?? throw Invalid();
        }
        catch (FormatException)
        {
            throw Invalid();
        }
        catch (JsonException)
        {
            throw Invalid();
        }
    }

    private static ValidationException Invalid() =>
        new([new ValidationFailure("cursor", "The cursor is invalid or has expired.")]);
}