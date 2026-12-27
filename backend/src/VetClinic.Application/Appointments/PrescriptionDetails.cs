namespace VetClinic.Application.Appointments;

/// <summary>A prescription as it is shown. The name and dosage form are those of the prescription (BR-22).</summary>
public sealed record PrescriptionDetails(
    Guid Id,
    Guid MedicationId,
    string MedicationName,
    string DosageForm,
    string Dosage,
    string Frequency,
    int DurationDays);
