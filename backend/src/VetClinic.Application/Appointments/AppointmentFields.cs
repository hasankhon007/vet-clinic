namespace VetClinic.Application.Appointments;

/// <summary>What the administrator enters to book or reschedule, not yet checked. The pet is separate (A6).</summary>
/// <param name="StartTime">An ISO 8601 date and time with an offset or Z.</param>
public sealed record AppointmentFields(
    Guid? VeterinarianId, string? StartTime, int? DurationMinutes, string? Complaint);
