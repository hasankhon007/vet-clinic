using VetClinic.Application.Auth;
using VetClinic.Application.Errors;
using VetClinic.Domain.Appointments;

namespace VetClinic.Application.Appointments;

/// <summary>What the commands on prescriptions have in common. They are not audited (A4).</summary>
internal static class PrescriptionChange
{
    /// <summary>The appointment, locked, if the current user may change its prescriptions now (BR-6).</summary>
    public static async Task<(Appointment Appointment, TransitionActor Actor)> LockAsync(
        IAppointmentStore appointments, ICurrentUser currentUser, Guid appointmentId, CancellationToken cancellationToken)
    {
        var appointment = await appointments.LockAsync(appointmentId, cancellationToken)
            ?? throw new NotFoundException("The appointment does not exist.");
        var actor = new TransitionActor(currentUser.Role, currentUser.EmployeeId);
        MedicalRecordRefusal.ThrowIfRefused(appointment.CheckMedicalRecordAccess(actor), "Prescriptions");
        return (appointment, actor);
    }
}
