namespace VetClinic.WebApi.Endpoints;

public sealed record AddPrescriptionRequest(Guid? MedicationId, string? Dosage, string? Frequency, int? DurationDays);
