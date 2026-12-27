namespace VetClinic.WebApi.Endpoints;

public sealed record AuditEntryResponse(
    long Id,
    Guid UserId,
    string UserName,
    DateTimeOffset Time,
    string Action,
    string? OldValue,
    string? NewValue,
    string? Reason);
