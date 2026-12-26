namespace VetClinic.Application.Employees;

/// <summary>What the administrator enters for a new employee, not yet checked.</summary>
public sealed record NewEmployee(
    string? FullName,
    string? Role,
    string? Specialization,
    string? Email,
    string? Password);
