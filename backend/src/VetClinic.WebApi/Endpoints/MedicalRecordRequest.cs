namespace VetClinic.WebApi.Endpoints;

/// <summary>Replaces all four fields: a missing or blank one becomes empty.</summary>
/// <param name="Weight">In kilograms, with at most three decimal places.</param>
public sealed record MedicalRecordRequest(
    decimal? Weight, string? Anamnesis, string? ExaminationNotes, string? Diagnosis);
