using VetClinic.Domain.Audit;

namespace VetClinic.Application.Audit;

/// <summary>Writes and reads the audit log. Nothing changes or deletes an entry (BR-3). Implemented in Infrastructure.</summary>
public interface IAuditLog
{
    /// <summary>
    /// Adds an entry that is stored by the save of the change it describes, so that neither exists without the other.
    /// </summary>
    void Add(AuditEntry entry);

    /// <summary>The entries of one appointment, the oldest first.</summary>
    Task<IReadOnlyList<AuditEntryDetails>> ListAsync(Guid appointmentId, CancellationToken cancellationToken);
}
