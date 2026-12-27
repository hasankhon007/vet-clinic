namespace VetClinic.WebApi.Endpoints;

/// <summary>The medication of a prescription cannot be changed (A20), so there is no field for it.</summary>
public sealed record ChangePrescriptionRequest(string? Dosage, string? Frequency, int? DurationDays);
