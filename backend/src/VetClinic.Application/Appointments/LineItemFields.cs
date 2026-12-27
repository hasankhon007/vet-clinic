namespace VetClinic.Application.Appointments;

/// <summary>What a request to add a line item sends, not yet checked.</summary>
public sealed record LineItemFields(Guid? ServiceId, Guid? MedicationId, decimal? Quantity);
