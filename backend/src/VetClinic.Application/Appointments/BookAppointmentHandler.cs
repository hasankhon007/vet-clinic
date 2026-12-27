using VetClinic.Application.Audit;
using VetClinic.Application.Auth;
using VetClinic.Application.Employees;
using VetClinic.Application.Errors;
using VetClinic.Application.Pets;
using VetClinic.Application.Transactions;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Audit;

namespace VetClinic.Application.Appointments;

/// <summary>Books an appointment. The administrator who books is responsible for it.</summary>
public sealed class BookAppointmentHandler(
    IAppointmentStore appointments,
    IPetStore pets,
    IEmployeeStore employees,
    IAuditLog auditLog,
    ITransactionRunner transactions,
    ICurrentUser currentUser,
    TimeProvider clock)
{
    public async Task<AppointmentDetails> HandleAsync(
        Guid? petId, AppointmentFields input, CancellationToken cancellationToken)
    {
        var administratorId = currentUser.EmployeeId
            ?? throw new InvalidOperationException("An administrator has an employee record.");
        var fields = input with { DurationMinutes = input.DurationMinutes ?? Appointment.DefaultDurationMinutes };

        var appointmentId = Guid.Empty;
        await transactions.RunAsync(
            async () => appointmentId = await BookAsync(administratorId, petId, fields, cancellationToken),
            cancellationToken);

        return await appointments.FindDetailsAsync(appointmentId, cancellationToken)
            ?? throw new NotFoundException("The appointment does not exist.");
    }

    private async Task<Guid> BookAsync(
        Guid administratorId, Guid? petId, AppointmentFields input, CancellationToken cancellationToken)
    {
        // Locked, so that the pet cannot be deleted while being booked (BR-16).
        var pet = petId is { } id ? await pets.LockAsync(id, cancellationToken) : null;
        // Locked, so that the veterinarian cannot be deactivated while being booked (BR-20).
        var veterinarian = input.VeterinarianId is { } veterinarianId
            ? (await employees.LockAsync([veterinarianId], cancellationToken)).SingleOrDefault()
            : null;
        var now = clock.GetUtcNow();

        var errors = new Dictionary<string, string[]>();
        if (pet is null)
        {
            errors["petId"] = ["Choose an existing pet."];
        }

        var checkedInput = AppointmentInput.Check(
            input, veterinarian, start => Appointment.MayStartAt(start, now), errors);
        if (checkedInput is null)
        {
            throw new ValidationException(errors);
        }

        // No error means that the pet and the veterinarian exist.
        if (pet!.DeletedAt is not null)
        {
            throw new ConflictException("The pet is deleted and cannot be booked.");
        }

        if (!veterinarian!.IsActive)
        {
            throw new ConflictException("The veterinarian is deactivated and cannot be assigned.");
        }

        var appointment = new Appointment(
            pet.Id,
            veterinarian.Id,
            administratorId,
            checkedInput.StartTime,
            checkedInput.DurationMinutes,
            checkedInput.Complaint,
            now);
        // A4: saved together with the appointment.
        auditLog.Add(new AuditEntry(
            appointment.Id,
            currentUser.UserId,
            now,
            AuditAction.Booked,
            oldValue: null,
            newValue: appointment.Status.ToString()));
        await appointments.AddAsync(appointment, cancellationToken);

        return appointment.Id;
    }
}
