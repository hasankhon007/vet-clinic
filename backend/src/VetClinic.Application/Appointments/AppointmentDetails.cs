namespace VetClinic.Application.Appointments;

/// <summary>A single appointment with its medical texts.</summary>
public sealed record AppointmentDetails(
    AppointmentSummary Summary, string? Anamnesis, string? ExaminationNotes, string? Diagnosis);
