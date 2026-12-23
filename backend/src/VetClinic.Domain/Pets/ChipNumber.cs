namespace VetClinic.Domain.Pets;

/// <summary>The stored form of a chip number, so that one chip is always written the same way (BR-14, A8).</summary>
public static class ChipNumber
{
    public const int MaxLength = 32;

    /// <summary>Strips spaces and dashes and writes letters in upper case. No format is assumed.</summary>
    /// <returns>Null when nothing is left, which means that the pet has no chip number.</returns>
    public static string? Normalize(string? input)
    {
        var compact = string.Concat((input ?? string.Empty)
            .Where(character => !char.IsWhiteSpace(character) && character != '-'))
            .ToUpperInvariant();

        return compact.Length == 0 ? null : compact;
    }
}
