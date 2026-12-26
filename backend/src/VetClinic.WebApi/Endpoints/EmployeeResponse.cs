namespace VetClinic.WebApi.Endpoints;

public sealed record EmployeeResponse(
    Guid Id,
    string FullName,
    string Role,
    string? Specialization,
    string Email,
    bool IsActive);
