using VetClinic.Domain.Audit;

namespace VetClinic.Application.Audit;

/// <param name="UserName">Full name of the employee, or the login email of a user without an employee record.</param>
public sealed record AuditEntryDetails(
    long Id,
    Guid UserId,
    string UserName,
    DateTimeOffset Time,
    AuditAction Action,
    string? OldValue,
    string? NewValue,
    string? Reason);
