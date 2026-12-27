using VetClinic.Application.Audit;
using VetClinic.Application.Auth;
using VetClinic.Application.Employees;
using VetClinic.Application.Errors;
using VetClinic.Application.Transactions;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Audit;

namespace VetClinic.Application.Appointments;

/// <summary>Moves an appointment to another status, if the state machine allows it, and records it (BR-1, BR-2).</summary>
public sealed class TransitionAppointmentHandler(
    IAppointmentStore appointments,
    IEmployeeStore employees,
    IAuditLog auditLog,
    ITransactionRunner transactions,
    ICurrentUser currentUser,
    TimeProvider clock)
{
    public async Task<AppointmentDetails> HandleAsync(
        Guid appointmentId, string? to, string? reason, CancellationToken cancellationToken)
    {
        var target = CheckInput(to, reason);

        await transactions.RunAsync(
            () => TransitionAsync(appointmentId, target, reason, cancellationToken), cancellationToken);

        return await appointments.FindDetailsAsync(appointmentId, cancellationToken)
            ?? throw new NotFoundException("The appointment does not exist.");
    }

    // Whether a reason is needed is not checked here, because the state machine decides that.
    private static AppointmentStatus CheckInput(string? to, string? reason)
    {
        var errors = new Dictionary<string, string[]>();
        var target = StatusName.Find(to);
        if (target is null)
        {
            errors["to"] = ["Choose an existing status."];
        }

        if (reason?.Trim().Length > AuditEntry.MaxReasonLength)
        {
            errors["reason"] = [$"Reason can have at most {AuditEntry.MaxReasonLength} characters."];
        }

        return errors.Count == 0 ? target!.Value : throw new ValidationException(errors);
    }

    private async Task TransitionAsync(
        Guid appointmentId, AppointmentStatus to, string? reason, CancellationToken cancellationToken)
    {
        var appointment = await appointments.LockAsync(appointmentId, cancellationToken)
            ?? throw new NotFoundException("The appointment does not exist.");
        // A new status makes the database check the overlap rule again. Without this lock, the change and a
        // simultaneous booking of the same veterinarian could wait for each other.
        await employees.LockAsync([appointment.VeterinarianId], cancellationToken);

        var from = appointment.Status;
        var facts = await appointments.GetTransitionFactsAsync(appointment, cancellationToken);
        var result = appointment.ChangeStatus(
            to, new TransitionActor(currentUser.Role, currentUser.EmployeeId), reason, facts);
        ThrowIfRefused(result, from, to);

        auditLog.Add(new AuditEntry(
            appointment.Id,
            currentUser.UserId,
            clock.GetUtcNow(),
            AuditAction.StatusChanged,
            oldValue: from.ToString(),
            newValue: to.ToString(),
            reason));
        await appointments.SaveChangesAsync(cancellationToken);
    }

    private static void ThrowIfRefused(TransitionResult result, AppointmentStatus from, AppointmentStatus to)
    {
        switch (result.Outcome)
        {
            case TransitionOutcome.Allowed:
                return;
            case TransitionOutcome.NotListed:
                throw new ConflictException($"An appointment cannot move from {from} to {to}.");
            case TransitionOutcome.Forbidden:
                throw new ForbiddenException($"You may not move this appointment from {from} to {to}.");
            case TransitionOutcome.ReasonRequired:
                throw new ValidationException(new Dictionary<string, string[]> { ["reason"] = ["Reason is required."] });
            case TransitionOutcome.GuardFailed:
                throw new ConflictException(
                    $"The appointment cannot move to {to} yet. {string.Join(' ', result.GuardFailures.Select(Describe))}");
            default:
                throw new InvalidOperationException($"Unknown transition outcome {result.Outcome}.");
        }
    }

    private static string Describe(GuardFailure failure) => failure switch
    {
        GuardFailure.DiagnosisMissing => "The diagnosis is not filled in.",
        GuardFailure.LineItemsMissing => "There are no line items.",
        GuardFailure.BalanceNotZero => "The balance is not zero.",
        GuardFailure.LineItemsExist => "Line items must be removed first.",
        GuardFailure.PrescriptionsExist => "Prescriptions must be removed first.",
        _ => throw new ArgumentOutOfRangeException(nameof(failure)),
    };
}
