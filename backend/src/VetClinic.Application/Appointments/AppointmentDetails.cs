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
}
