using System.Diagnostics.CodeAnalysis;

namespace VetClinic.Domain.Owners;

/// <summary>Phone numbers in international format: a plus sign followed by digits (BR-13).</summary>
public static class PhoneNumber
{
    private const int MinimumDigits = 8;
    private const int MaximumDigits = 15;

    /// <summary>The length of the longest stored number, with its plus sign.</summary>
    public const int MaxLength = MaximumDigits + 1;

    /// <summary>
    /// Strips spaces, dashes and brackets, and accepts a leading plus sign followed by 8 to 15 digits (A7).
    /// No country code is assumed.
    /// </summary>
    public static bool TryNormalize(string? input, [NotNullWhen(true)] out string? phone)
    {
        var compact = string.Concat((input ?? string.Empty).Where(character => !IsSeparator(character)));

        var valid = compact.Length is > MinimumDigits and <= MaxLength
            && compact[0] == '+'
            && compact.Skip(1).All(char.IsAsciiDigit);

        phone = valid ? compact : null;
        return valid;
    }

    private static bool IsSeparator(char character) =>
        char.IsWhiteSpace(character) || character is '-' or '(' or ')' or '[' or ']';
}
