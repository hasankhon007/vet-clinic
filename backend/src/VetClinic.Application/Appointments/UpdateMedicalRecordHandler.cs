using VetClinic.Application.Auth;
using VetClinic.Application.Employees;
using VetClinic.Application.Errors;
using VetClinic.Application.Transactions;
using VetClinic.Domain.Appointments;

namespace VetClinic.Application.Appointments;

/// <summary>Replaces the four medical fields of an appointment in progress (BR-6). It is not audited (A4).</summary>
public sealed class UpdateMedicalRecordHandler(
    IAppointmentStore appointments,
    IEmployeeStore employees,
    ITransactionRunner transactions,
    ICurrentUser currentUser)
{
    public async Task<AppointmentDetails> HandleAsync(
        Guid appointmentId, MedicalRecordFields input, CancellationToken cancellationToken)
    {
        await transactions.RunAsync(() => UpdateAsync(appointmentId, input, cancellationToken), cancellationToken);

        return await appointments.FindDetailsAsync(appointmentId, cancellationToken)
            ?? throw new NotFoundException("The appointment does not exist.");
    }

    private async Task UpdateAsync(Guid appointmentId, MedicalRecordFields input, CancellationToken cancellationToken)
    {
        var appointment = await appointments.LockAsync(appointmentId, cancellationToken)
            ?? throw new NotFoundException("The appointment does not exist.");
        var actor = new TransitionActor(currentUser.Role, currentUser.EmployeeId);
        ThrowIfRefused(appointment.CheckMedicalRecordAccess(actor));
        CheckInput(input);

        // PostgreSQL can check the overlap rule again when any column of the row changes. Without this lock, the
        // change and a simultaneous booking of the same veterinarian could wait for each other.
        await employees.LockAsync([appointment.VeterinarianId], cancellationToken);

        appointment.UpdateMedicalRecord(
            actor, input.Weight, input.Anamnesis, input.ExaminationNotes, input.Diagnosis);
        await appointments.SaveChangesAsync(cancellationToken);
    }

    private static void ThrowIfRefused(MedicalRecordAccess access)
    {
        switch (access)
        {
            case MedicalRecordAccess.Allowed:
                return;
            case MedicalRecordAccess.NotAssigned:
                throw new ForbiddenException("Only the assigned veterinarian may change the medical record.");
            case MedicalRecordAccess.NotInProgress:
                throw new ConflictException("The medical record can be changed only while the appointment is in progress.");
            default:
                throw new InvalidOperationException($"Unknown medical record access {access}.");
        }
    }

    private static void CheckInput(MedicalRecordFields input)
    {
        var errors = new Dictionary<string, string[]>();
        if (input.Weight is { } weight && !PetWeight.IsValid(weight))
        {
            errors["weight"] =
            [
                weight switch
                {
                    <= 0 => "Enter a weight in kilograms above zero, such as 4.25.",
                    > PetWeight.MaxValue => "Weight is too large.",
                    _ => $"Weight can have at most {PetWeight.DecimalPlaces} decimal places.",
                },
            ];
        }

        CheckText(input.Anamnesis, "anamnesis", "Anamnesis", errors);
        CheckText(input.ExaminationNotes, "examinationNotes", "Examination notes", errors);
        CheckText(input.Diagnosis, "diagnosis", "Diagnosis", errors);

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }

    private static void CheckText(string? value, string field, string label, Dictionary<string, string[]> errors)
    {
        if (value?.Trim().Length > Appointment.MaxMedicalTextLength)
        {
            errors[field] = [$"{label} can have at most {Appointment.MaxMedicalTextLength} characters."];
        }
    }
}
