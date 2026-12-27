using VetClinic.Application.Audit;
using VetClinic.Application.Auth;
using VetClinic.Application.Errors;
using VetClinic.Application.Transactions;
using VetClinic.Domain.Audit;

namespace VetClinic.Application.Appointments;

/// <summary>Removes a line item from an appointment in progress and records it (BR-2, BR-6).</summary>
public sealed class RemoveLineItemHandler(
    IAppointmentStore appointments,
    IAuditLog auditLog,
    ITransactionRunner transactions,
    ICurrentUser currentUser,
    TimeProvider clock)
{
    public async Task<AppointmentDetails> HandleAsync(
        Guid appointmentId, Guid lineItemId, CancellationToken cancellationToken)
    {
        await transactions.RunAsync(
            () => RemoveAsync(appointmentId, lineItemId, cancellationToken), cancellationToken);

        return await appointments.FindDetailsAsync(appointmentId, cancellationToken)
            ?? throw new NotFoundException("The appointment does not exist.");
    }

    private async Task RemoveAsync(Guid appointmentId, Guid lineItemId, CancellationToken cancellationToken)
    {
        await LineItemChange.LockAsync(appointments, currentUser, appointmentId, cancellationToken);
        var item = await appointments.FindLineItemAsync(appointmentId, lineItemId, cancellationToken)
            ?? throw new NotFoundException("The line item does not exist.");

        await LineItemChange.ThrowIfTotalWouldNotCoverPaymentsAsync(
            appointments, appointmentId, item.Id, newAmount: 0m, cancellationToken);

        appointments.RemoveLineItem(item);
        LineItemChange.Record(
            auditLog,
            currentUser,
            clock,
            appointmentId,
            AuditAction.LineItemRemoved,
            oldValue: LineItemChange.Describe(item.Name, item.Quantity, item.UnitPrice),
            newValue: null);
        await appointments.SaveChangesAsync(cancellationToken);
    }
}
