namespace VetClinic.WebApi.Endpoints;

/// <summary>Exactly one of the two IDs is given.</summary>
public sealed record AddLineItemRequest(Guid? ServiceId, Guid? MedicationId, decimal? Quantity);
