namespace VetClinic.WebApi.Endpoints;

/// <param name="StartTime">ISO 8601 with an offset or Z.</param>
/// <param name="DurationMinutes">30 when omitted (BR-5).</param>
public sealed record BookAppointmentRequest(
    Guid? PetId, Guid? VeterinarianId, string? StartTime, int? DurationMinutes, string? Complaint);
