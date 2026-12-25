namespace VetClinic.Domain.Catalog;

/// <summary>The stored form of a service code or a medication SKU, so that letter case does not make two of one (A12).</summary>
public static class CatalogCode
{
    public const int MaxLength = 50;

    /// <summary>Trims the text and writes letters in upper case. No format is assumed.</summary>
    /// <returns>Null when nothing is left.</returns>
    public static string? Normalize(string? input) =>
        string.IsNullOrWhiteSpace(input) ? null : input.Trim().ToUpperInvariant();
}
