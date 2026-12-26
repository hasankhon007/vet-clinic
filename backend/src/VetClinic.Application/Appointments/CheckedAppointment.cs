namespace VetClinic.Application.Appointments;

/// <summary>Fields of an appointment that passed the checks.</summary>
internal sealed record CheckedAppointment(DateTimeOffset StartTime, int DurationMinutes, string Complaint);
