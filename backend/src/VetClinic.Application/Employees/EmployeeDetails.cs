using VetClinic.Domain.Users;

namespace VetClinic.Application.Employees;

public sealed record EmployeeDetails(
    Guid Id,
    string FullName,
    Role Role,
    string? Specialization,
    string Email,
    bool IsActive);
