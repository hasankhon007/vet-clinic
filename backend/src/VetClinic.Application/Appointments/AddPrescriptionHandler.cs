using VetClinic.Application.Auth;
using VetClinic.Application.Catalog;
using VetClinic.Application.Errors;
using VetClinic.Application.Transactions;

namespace VetClinic.Application.Appointments;

/// <summary>Prescribes a medication in an appointment in progress (BR-6).</summary>
public sealed class AddPrescriptionHandler(
    IAppointmentStore appointments,
    IMedicationStore medications,
    ITransactionRunner transactions,
    ICurrentUser currentUser)
{
    public async Task<AppointmentDetails> HandleAsync(
        Guid appointmentId, Guid? medicationId, PrescriptionFields input, CancellationToken cancellationToken)
    {
        await transactions.RunAsync(
            () => AddAsync(appointmentId, medicationId, input, cancellationToken), cancellationToken);

        return await appointments.FindDetailsAsync(appointmentId, cancellationToken)
            ?? throw new NotFoundException("The appointment does not exist.");
    }

    private async Task AddAsync(
        Guid appointmentId, Guid? medicationId, PrescriptionFields input, CancellationToken cancellationToken)
    {
        var (appointment, actor) = await PrescriptionChange.LockAsync(
            appointments, currentUser, appointmentId, cancellationToken);
        var errors = new Dictionary<string, string[]>();
        var medication = medicationId is { } id ? await medications.FindAsync(id, cancellationToken) : null;
        if (medication is null)
        {
            errors["medicationId"] = ["Choose an existing medication."];
        }

        var prescription = CheckedPrescription.From(input, errors);
        // BR-17
        if (!medication!.IsActive)
        {
            throw new ConflictException("The medication is deactivated and cannot be prescribed.");
        }

        appointments.AddPrescription(appointment.AddPrescription(
            actor, medication, prescription.Dosage, prescription.Frequency, prescription.DurationDays));
        await appointments.SaveChangesAsync(cancellationToken);
    }
}
