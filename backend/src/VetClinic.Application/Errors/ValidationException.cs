namespace VetClinic.Application.Errors;

/// <summary>The input is invalid. Answered with 400.</summary>
public sealed class ValidationException(IReadOnlyDictionary<string, string[]> errors)
    : Exception("One or more validation errors occurred.")
{
    /// <summary>Messages grouped by the name of the invalid field.</summary>
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
}
