namespace VetClinic.WebApi.Endpoints;

/// <summary>The body of both creating and updating an owner.</summary>
public sealed record OwnerRequest(string? FullName, string? Phone, string? Email);
