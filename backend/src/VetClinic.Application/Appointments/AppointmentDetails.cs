using VetClinic.Application.Auth;
using VetClinic.Domain.Appointments;

namespace VetClinic.Application.Appointments;

public sealed record AppointmentDetails(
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
    AppointmentStatus Status)
{
    public bool CanBeRescheduled => Appointment.AllowsRescheduling(Status);

    /// <summary>What this user may ask for next. The UI shows these and repeats no transition rule (BR-1).</summary>
    public IReadOnlyList<AvailableTransition> AvailableTransitionsFor(ICurrentUser user) =>
        AppointmentStateMachine.GetAvailable(
            Status, new TransitionActor(user.Role, user.EmployeeId), VeterinarianId);
}
