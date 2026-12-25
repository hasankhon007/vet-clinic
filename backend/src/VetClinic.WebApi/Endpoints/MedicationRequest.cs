namespace VetClinic.WebApi.Endpoints;

/// <summary>A new medication, or the changes of an existing one. The active flag has its own endpoints.</summary>
public sealed record MedicationRequest(
    string? Sku, string? Name, string? DosageForm, decimal? PurchasePrice, decimal? SalePrice);
