namespace VetClinic.WebApi.Endpoints;

public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt);
