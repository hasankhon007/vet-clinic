using VetClinic.Application.Auth;
using VetClinic.Application.Errors;
using VetClinic.Application.Transactions;

namespace VetClinic.Application.Appointments;

/// <summary>
/// Changes dosage, frequency and course duration of a prescription of an appointment in progress (BR-6). The medication
/// stays (A20), also when it has been deactivated meanwhile.
/// </summary>
public sealed class ChangePrescriptionHandler(
    IAppointmentStore appointments,
    ITransactionRunner transactions,
    ICurrentUser currentUser)
{
    public async Task<AppointmentDetails> HandleAsync(
        Guid appointmentId, Guid prescriptionId, PrescriptionFields input, CancellationToken cancellationToken)
    {
        await transactions.RunAsync(
            () => ChangeAsync(appointmentId, prescriptionId, input, cancellationToken), cancellationToken);

        return await appointments.FindDetailsAsync(appointmentId, cancellationToken)
            ?? throw new NotFoundException("The appointment does not exist.");
    }

    private async Task ChangeAsync(
        Guid appointmentId, Guid prescriptionId, PrescriptionFields input, CancellationToken cancellationToken)
    {
        var (appointment, actor) = await PrescriptionChange.LockAsync(
            appointments, currentUser, appointmentId, cancellationToken);
        var prescription = await appointments.FindPrescriptionAsync(appointmentId, prescriptionId, cancellationToken)
            ?? throw new NotFoundException("The prescription does not exist.");
        var checkedFields = CheckedPrescription.From(input);

        appointment.ChangePrescription(
            actor, prescription, checkedFields.Dosage, checkedFields.Frequency, checkedFields.DurationDays);
        await appointments.SaveChangesAsync(cancellationToken);
    }
}
