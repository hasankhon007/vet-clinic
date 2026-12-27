namespace VetClinic.WebApi.Endpoints;

public sealed record PetHistoryAppointmentResponse(
    Guid Id,
    DateTimeOffset StartTime,
    Guid VeterinarianId,
    string VeterinarianName,
    string Status,
    string? Diagnosis);
