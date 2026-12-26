namespace VetClinic.WebApi.Endpoints;

public sealed record VeterinarianResponse(Guid Id, string FullName, bool IsActive);
