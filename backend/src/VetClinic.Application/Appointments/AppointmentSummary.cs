using VetClinic.Application.Auth;
using VetClinic.Domain.Appointments;
using VetClinic.Domain.Users;

namespace VetClinic.Application.Appointments;

/// <summary>An appointment as the list shows it, without the long medical texts.</summary>
public sealed record AppointmentSummary(
    Guid Id,
    Guid PetId,
    string PetName,
    Guid VeterinarianId,
    string VeterinarianName,
    Guid AdministratorId,
    string AdministratorName,
    DateTimeOffset StartTime,
    int DurationMinutes,
    DateTimeOffset EndTime,
    string Complaint,
    decimal? Weight,
    AppointmentStatus Status)
{
    /// <summary>What this user may ask for next. The UI shows these and repeats no transition rule (BR-1).</summary>
    public IReadOnlyList<AvailableTransition> AvailableTransitionsFor(ICurrentUser user) =>
        AppointmentStateMachine.GetAvailable(
            Status, new TransitionActor(user.Role, user.EmployeeId), VeterinarianId);

    /// <summary>Whether this user may reschedule it now: an administrator, while its status allows it (BR-5).</summary>
    public bool CanBeRescheduledBy(ICurrentUser user) =>
        user.Role == Role.Administrator && Appointment.AllowsRescheduling(Status);

    /// <summary>Whether this user may change the medical record now (BR-6).</summary>
    public bool MedicalRecordCanBeEditedBy(ICurrentUser user) =>
        Appointment.CheckMedicalRecordAccess(
            Status, VeterinarianId, new TransitionActor(user.Role, user.EmployeeId)) == MedicalRecordAccess.Allowed;
}
