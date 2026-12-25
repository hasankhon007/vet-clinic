namespace VetClinic.Domain.Appointments;

/// <summary>What the guards of T3, T4 and R2 need to know about the appointment.</summary>
public sealed record TransitionFacts(string? Diagnosis, int LineItemCount, int PrescriptionCount, decimal Balance);
