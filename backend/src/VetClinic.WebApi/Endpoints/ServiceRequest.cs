namespace VetClinic.WebApi.Endpoints;

/// <summary>A new service, or the changes of an existing one. The active flag has its own endpoints.</summary>
public sealed record ServiceRequest(
    string? Code, string? Name, string? Category, int? DurationMinutes, decimal? Price);
