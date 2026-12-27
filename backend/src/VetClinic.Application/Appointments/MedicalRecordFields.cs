namespace VetClinic.Application.Appointments;

/// <summary>The medical fields that the veterinarian enters, not yet checked. A missing one is stored as empty.</summary>
/// <param name="Weight">In kilograms.</param>
public sealed record MedicalRecordFields(
    decimal? Weight, string? Anamnesis, string? ExaminationNotes, string? Diagnosis);
