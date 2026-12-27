namespace VetClinic.Application.Appointments;

/// <summary>What a request says about how to take a medication, not yet checked.</summary>
public sealed record PrescriptionFields(string? Dosage, string? Frequency, int? DurationDays);
