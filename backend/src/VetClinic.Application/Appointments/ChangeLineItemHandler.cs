using VetClinic.Application.Audit;
using VetClinic.Application.Auth;
using VetClinic.Application.Errors;
using VetClinic.Application.Transactions;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Audit;

namespace VetClinic.Application.Appointments;

/// <summary>
/// Changes the quantity of a line item of an appointment in progress and records it (BR-2, BR-6). The unit price stays
/// (BR-9), also when the item has been deactivated meanwhile (A12).
/// </summary>
public sealed class ChangeLineItemHandler(
    IAppointmentStore appointments,
    IAuditLog auditLog,
    ITransactionRunner transactions,
    ICurrentUser currentUser,
    TimeProvider clock)
{
    public async Task<AppointmentDetails> HandleAsync(
        Guid appointmentId, Guid lineItemId, decimal? quantity, CancellationToken cancellationToken)
    {
        await transactions.RunAsync(
            () => ChangeAsync(appointmentId, lineItemId, quantity, cancellationToken), cancellationToken);

        return await appointments.FindDetailsAsync(appointmentId, cancellationToken)
            ?? throw new NotFoundException("The appointment does not exist.");
    }

    private async Task ChangeAsync(
        Guid appointmentId, Guid lineItemId, decimal? quantity, CancellationToken cancellationToken)
    {
        var (appointment, actor) = await LineItemChange.LockAsync(
            appointments, currentUser, appointmentId, cancellationToken);
        var item = await appointments.FindLineItemAsync(appointmentId, lineItemId, cancellationToken)
            ?? throw new NotFoundException("The line item does not exist.");
        if (LineItemChange.QuantityError(quantity) is { } error)
        {
            throw new ValidationException(new Dictionary<string, string[]> { ["quantity"] = [error] });
        }

        // Nothing changes, so nothing is recorded.
        if (quantity == item.Quantity)
        {
            return;
        }

        await LineItemChange.ThrowIfTotalWouldNotCoverPaymentsAsync(
            appointments, appointmentId, item.Id, LineItem.AmountOf(quantity!.Value, item.UnitPrice), cancellationToken);

        var oldValue = LineItemChange.Describe(item.Name, item.Quantity, item.UnitPrice);
        appointment.ChangeQuantity(actor, item, quantity!.Value);
        LineItemChange.Record(
            auditLog,
            currentUser,
            clock,
            appointment.Id,
            AuditAction.LineItemQuantityChanged,
            oldValue,
            LineItemChange.Describe(item.Name, item.Quantity, item.UnitPrice));
        await appointments.SaveChangesAsync(cancellationToken);
    }
}
