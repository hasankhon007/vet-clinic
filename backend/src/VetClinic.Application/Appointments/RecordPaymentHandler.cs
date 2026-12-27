using System.Globalization;
using VetClinic.Application.Audit;
using VetClinic.Application.Auth;
using VetClinic.Application.Errors;
using VetClinic.Application.Transactions;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Audit;
using VetClinic.Domain.Catalog;

namespace VetClinic.Application.Appointments;

/// <summary>Records a payment of a ready appointment, and records that in the audit log (BR-2, BR-11).</summary>
public sealed class RecordPaymentHandler(
    IAppointmentStore appointments,
    IAuditLog auditLog,
    ITransactionRunner transactions,
    ICurrentUser currentUser,
    TimeProvider clock)
{
    public async Task<AppointmentDetails> HandleAsync(
        Guid appointmentId, decimal? amount, CancellationToken cancellationToken)
    {
        await transactions.RunAsync(
            () => RecordAsync(appointmentId, amount, cancellationToken), cancellationToken);

        return await appointments.FindDetailsAsync(appointmentId, cancellationToken)
            ?? throw new NotFoundException("The appointment does not exist.");
    }

    private async Task RecordAsync(Guid appointmentId, decimal? amount, CancellationToken cancellationToken)
    {
        // The lock makes simultaneous payments wait, so that each one sees the balance left by the one before.
        var appointment = await appointments.LockAsync(appointmentId, cancellationToken)
            ?? throw new NotFoundException("The appointment does not exist.");
        if (!Appointment.AcceptsPayments(appointment.Status))
        {
            throw new ConflictException("Payments can be recorded only while the appointment is ready.");
        }

        if (amount is not { } value || !Payment.IsValidAmount(value))
        {
            throw new ValidationException(
                new Dictionary<string, string[]> { ["amount"] = [AmountError(amount)] });
        }

        var items = await appointments.ListLineItemsAsync(appointmentId, cancellationToken);
        var paid = await appointments.GetAmountPaidAsync(appointmentId, cancellationToken);
        var balance = Payment.BalanceOf(
            LineItem.TotalOf(items.Select(item => LineItem.AmountOf(item.Quantity, item.UnitPrice))), [paid]);
        if (value > balance)
        {
            throw new ConflictException(Text($"The amount is larger than the balance of {balance:0.00}."));
        }

        var now = clock.GetUtcNow();
        appointments.AddPayment(appointment.RecordPayment(value, balance, now, currentUser.EmployeeId!.Value));
        auditLog.Add(new AuditEntry(
            appointment.Id,
            currentUser.UserId,
            now,
            AuditAction.PaymentRecorded,
            oldValue: Text($"Balance {balance:0.00}"),
            newValue: Text($"Paid {value:0.00}, balance {balance - value:0.00}")));
        await appointments.SaveChangesAsync(cancellationToken);
    }

    private static string AmountError(decimal? amount) => amount switch
    {
        null or <= 0 => "Enter an amount above zero, such as 100.00.",
        > Price.MaxValue => "Amount is too large.",
        _ => $"Amount can have at most {Price.DecimalPlaces} decimal places.",
    };

    private static string Text(FormattableString text) => FormattableString.Invariant(text);
}
