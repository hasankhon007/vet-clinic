using VetClinic.Domain.Appointments;

namespace VetClinic.Application.Pets;

public sealed record PetHistoryAppointment(
    Guid Id,
    DateTimeOffset StartTime,
    Guid VeterinarianId,
    string VeterinarianName,
    AppointmentStatus Status,
    string? Diagnosis);
