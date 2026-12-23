namespace VetClinic.WebApi.Endpoints;

public sealed record CreateOwnerLoginRequest(string? Email, string? Password);
