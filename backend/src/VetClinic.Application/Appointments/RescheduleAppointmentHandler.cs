using VetClinic.Application.Employees;
using VetClinic.Application.Errors;
using VetClinic.Application.Transactions;

namespace VetClinic.Application.Appointments;

/// <summary>Changes the start, duration, veterinarian and complaint of a scheduled appointment (BR-5, A6).</summary>
public sealed class RescheduleAppointmentHandler(
    IAppointmentStore appointments,
    IEmployeeStore employees,
    ITransactionRunner transactions,
    TimeProvider clock)
{
    public async Task<AppointmentDetails> HandleAsync(
        Guid appointmentId, AppointmentFields input, CancellationToken cancellationToken)
    {
        await transactions.RunAsync(
            () => RescheduleAsync(appointmentId, input, cancellationToken), cancellationToken);

        return await appointments.FindDetailsAsync(appointmentId, cancellationToken)
            ?? throw new NotFoundException("The appointment does not exist.");
    }

    private async Task RescheduleAsync(
        Guid appointmentId, AppointmentFields input, CancellationToken cancellationToken)
    {
        var appointment = await appointments.LockAsync(appointmentId, cancellationToken)
            ?? throw new NotFoundException("The appointment does not exist.");
        if (!appointment.MayBeRescheduled)
        {
            throw new ConflictException("Only a scheduled appointment can be changed.");
        }

        // The new veterinarian is locked so that they cannot be deactivated meanwhile (BR-20). The current one is
        // locked too, because two appointments that swap veterinarians would otherwise wait for each other.
        var newVeterinarianId = input.VeterinarianId ?? Guid.Empty;
        var locked = await employees.LockAsync([appointment.VeterinarianId, newVeterinarianId], cancellationToken);
        var veterinarian = locked.SingleOrDefault(employee => employee.Id == newVeterinarianId);
        var now = clock.GetUtcNow();

        var errors = new Dictionary<string, string[]>();
        var checkedInput = AppointmentInput.Check(
                input, veterinarian, start => appointment.MayMoveTo(start, now), errors)
            ?? throw new ValidationException(errors);

        // No error means that the veterinarian exists.
        if (!veterinarian!.IsActive)
        {
            throw new ConflictException("The veterinarian is deactivated and cannot be assigned.");
        }

        appointment.Reschedule(
            veterinarian.Id,
            checkedInput.StartTime,
            checkedInput.DurationMinutes,
            checkedInput.Complaint,
            now);
        await appointments.SaveChangesAsync(cancellationToken);
    }
}
