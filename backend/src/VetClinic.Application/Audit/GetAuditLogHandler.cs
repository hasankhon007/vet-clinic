using VetClinic.Application.Appointments;
using VetClinic.Application.Errors;

namespace VetClinic.Application.Audit;

/// <summary>The audit log of one appointment (A5).</summary>
public sealed class GetAuditLogHandler(IAppointmentStore appointments, IAuditLog auditLog)
{
    public async Task<IReadOnlyList<AuditEntryDetails>> HandleAsync(
        Guid appointmentId, CancellationToken cancellationToken)
    {
        if (await appointments.FindDetailsAsync(appointmentId, cancellationToken) is null)
        {
            throw new NotFoundException("The appointment does not exist.");
        }

        return await auditLog.ListAsync(appointmentId, cancellationToken);
    }
}
