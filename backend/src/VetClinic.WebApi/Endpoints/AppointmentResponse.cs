namespace VetClinic.WebApi.Endpoints;

public sealed record AppointmentResponse(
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
    string Status,
    bool CanBeRescheduled);
