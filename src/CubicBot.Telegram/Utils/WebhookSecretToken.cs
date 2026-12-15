using System.Buffers;
using System.Security.Cryptography;
using System.Text.Unicode;

namespace CubicBot.Telegram.Utils;

public static class WebhookSecretToken
{
    public const string HeaderName = "X-Telegram-Bot-Api-Secret-Token";
    public const int MinLength = 1;
    public const int MaxLength = 256;
    public const int DefaultLength = 64;

    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789_-";
    private static readonly SearchValues<char> s_allowedChars = SearchValues.Create(Alphabet);

    public static string Generate(int length = DefaultLength)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(length, MinLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, MaxLength);

        return RandomNumberGenerator.GetString(Alphabet, length);
    }

    public static bool IsValid(ReadOnlySpan<char> token) =>
        token.Length is >= MinLength and <= MaxLength &&
        !token.ContainsAnyExcept(s_allowedChars);

    public static bool FixedTimeEquals(ReadOnlySpan<char> actual, ReadOnlySpan<byte> expectedUtf8)
    {
        if (actual.Length != expectedUtf8.Length || actual.Length is < MinLength or > MaxLength)
            return false;

        Span<byte> actualUtf8 = stackalloc byte[MaxLength];
        var status = Utf8.FromUtf16(actual, actualUtf8, out _, out var bytesWritten, replaceInvalidSequences: false);
        if (status != OperationStatus.Done || bytesWritten != expectedUtf8.Length)
            return false;

        return CryptographicOperations.FixedTimeEquals(actualUtf8.Slice(0, bytesWritten), expectedUtf8);
    }
}
