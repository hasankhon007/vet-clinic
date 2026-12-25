namespace VetClinic.Application.Catalog;

public sealed record MedicationDetails(
    Guid Id,
    string Sku,
    string Name,
    string DosageForm,
    decimal PurchasePrice,
    decimal SalePrice,
    bool IsActive);
