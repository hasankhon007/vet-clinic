namespace VetClinic.Domain.Audit;

/// <summary>What an <see cref="AuditEntry"/> records.</summary>
public enum AuditAction
{
    /// <summary>The appointment was booked (A4).</summary>
    Booked,

    StatusChanged,

    LineItemAdded,

    LineItemQuantityChanged,

    LineItemRemoved,

    PaymentRecorded,
}
