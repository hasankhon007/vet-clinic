namespace VetClinic.WebApi.Endpoints;

public sealed record CreateEmployeeRequest(
    string? FullName,
    string? Role,
    string? Specialization,
    string? Email,
    string? Password);
