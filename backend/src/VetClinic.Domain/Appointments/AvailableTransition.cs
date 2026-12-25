namespace VetClinic.Domain.Appointments;

/// <summary>A transition that a user may ask for from the current status.</summary>
public sealed record AvailableTransition(AppointmentStatus To, bool RequiresReason);
