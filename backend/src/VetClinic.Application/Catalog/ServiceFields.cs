namespace VetClinic.Application.Catalog;

/// <summary>What the administrator enters for a new or changed service, not yet checked.</summary>
public sealed record ServiceFields(string? Code, string? Name, string? Category, int? DurationMinutes, decimal? Price);
