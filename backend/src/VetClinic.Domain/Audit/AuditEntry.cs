namespace VetClinic.Domain.Audit;

/// <summary>One recorded change of an appointment (BR-2). It has no method that changes it (BR-3).</summary>
public sealed class AuditEntry
{
    public const int MaxReasonLength = 1000;

    /// <param name="userId">User ID of the person who made the change.</param>
    /// <param name="oldValue">Null when there was no value before.</param>
    /// <param name="newValue">Null when there is no value any more.</param>
    /// <param name="reason">Why the change was made. A blank one is stored as none.</param>
    public AuditEntry(
        Guid appointmentId,
        Guid userId,
        DateTimeOffset time,
        AuditAction action,
        string? oldValue,
        string? newValue,
        string? reason = null)
    {
        if (appointmentId == Guid.Empty)
        {
            throw new ArgumentException("An audit entry belongs to an appointment.", nameof(appointmentId));
        }

        if (userId == Guid.Empty)
        {
            throw new ArgumentException("An audit entry names a user.", nameof(userId));
        }

        var givenReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (givenReason?.Length > MaxReasonLength)
        {
            throw new ArgumentOutOfRangeException(nameof(reason));
        }

        AppointmentId = appointmentId;
        UserId = userId;
        Time = time.ToUniversalTime();
        Action = action;
        OldValue = oldValue;
        NewValue = newValue;
        Reason = givenReason;
    }

    // Used by EF Core, so that stored values are not checked again when they are read.
    private AuditEntry()
    {
    }

    /// <summary>
    /// Assigned by the database in ascending order, so that the entries of an appointment keep their order even when
    /// they have the same time.
    /// </summary>
    public long Id { get; private set; }

    public Guid AppointmentId { get; private set; }

    public Guid UserId { get; private set; }

    public DateTimeOffset Time { get; private set; }

    public AuditAction Action { get; private set; }

    public string? OldValue { get; private set; }

    public string? NewValue { get; private set; }

    public string? Reason { get; private set; }
}
