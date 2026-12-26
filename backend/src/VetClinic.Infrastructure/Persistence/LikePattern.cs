namespace VetClinic.Infrastructure.Persistence;

/// <summary>Patterns for <c>ILIKE</c> searches in which the searched text has no special characters.</summary>
internal static class LikePattern
{
    public const string Escape = "\\";

    /// <summary>A pattern that matches any value containing the text.</summary>
    public static string Containing(string text) => $"%{EscapeText(text)}%";

    private static string EscapeText(string text) => text
        .Replace(Escape, Escape + Escape)
        .Replace("%", Escape + "%")
        .Replace("_", Escape + "_");
}
