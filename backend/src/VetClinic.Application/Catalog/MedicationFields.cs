namespace VetClinic.Application.Catalog;

/// <summary>What the administrator enters for a new or changed medication, not yet checked.</summary>
public sealed record MedicationFields(
    string? Sku, string? Name, string? DosageForm, decimal? PurchasePrice, decimal? SalePrice);
