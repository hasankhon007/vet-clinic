namespace VetClinic.Application.Catalog;

/// <summary>Fields of a medication that passed the checks.</summary>
internal sealed record CheckedMedication(
    string Sku, string Name, string DosageForm, decimal PurchasePrice, decimal SalePrice);
