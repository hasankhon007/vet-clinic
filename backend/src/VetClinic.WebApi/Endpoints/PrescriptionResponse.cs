namespace VetClinic.WebApi.Endpoints;

/// <param name="DurationDays">Length of the course in days.</param>
public sealed record PrescriptionResponse(
    Guid Id,
    Guid MedicationId,
    string MedicationName,
    string DosageForm,
    string Dosage,
    string Frequency,
    int DurationDays);
