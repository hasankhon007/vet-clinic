namespace VetClinic.WebApi.Endpoints;

public sealed record OwnerResponse(
    Guid Id, string FullName, string Phone, string? Email, string? LoginEmail, bool IsDeleted);
