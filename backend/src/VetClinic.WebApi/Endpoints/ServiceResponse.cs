namespace VetClinic.WebApi.Endpoints;

public sealed record ServiceResponse(
    Guid Id, string Code, string Name, string Category, int DurationMinutes, decimal Price, bool IsActive);
