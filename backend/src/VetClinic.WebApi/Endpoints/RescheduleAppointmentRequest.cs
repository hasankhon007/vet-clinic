namespace VetClinic.WebApi.Endpoints;

/// <summary>Has no pet, because an appointment keeps the one it was booked for (A6). Every field is required.</summary>
/// <param name="StartTime">ISO 8601 with an offset or Z.</param>
public sealed record RescheduleAppointmentRequest(
    Guid? VeterinarianId, string? StartTime, int? DurationMinutes, string? Complaint);
