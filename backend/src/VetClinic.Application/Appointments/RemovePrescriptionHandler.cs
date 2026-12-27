using VetClinic.Application.Auth;
using VetClinic.Application.Errors;
using VetClinic.Application.Transactions;

namespace VetClinic.Application.Appointments;

/// <summary>Removes a prescription from an appointment in progress (BR-6).</summary>
public sealed class RemovePrescriptionHandler(
    IAppointmentStore appointments,
    ITransactionRunner transactions,
    ICurrentUser currentUser)
{
    public async Task<AppointmentDetails> HandleAsync(
        Guid appointmentId, Guid prescriptionId, CancellationToken cancellationToken)
    {
        await transactions.RunAsync(
            () => RemoveAsync(appointmentId, prescriptionId, cancellationToken), cancellationToken);

        return await appointments.FindDetailsAsync(appointmentId, cancellationToken)
            ?? throw new NotFoundException("The appointment does not exist.");
    }

    private async Task RemoveAsync(Guid appointmentId, Guid prescriptionId, CancellationToken cancellationToken)
    {
        await PrescriptionChange.LockAsync(appointments, currentUser, appointmentId, cancellationToken);
        var prescription = await appointments.FindPrescriptionAsync(appointmentId, prescriptionId, cancellationToken)
            ?? throw new NotFoundException("The prescription does not exist.");

        appointments.RemovePrescription(prescription);
        await appointments.SaveChangesAsync(cancellationToken);
    }
}
